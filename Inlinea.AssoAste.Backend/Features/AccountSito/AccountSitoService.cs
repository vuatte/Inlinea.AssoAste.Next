using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.AccountSito;

public record UtenteSito(int Id, string? Nome, string? Cognome, string Email, Guid Stamp);
public record ConsensoSito(int Id, string Descrizione, bool Obbligatorio, bool Newsletter, bool Attivo);
public record ProfiloSito(int Id, string? Nome, string? Cognome, string Email, string? Telefono, string? CodiceFiscale, IReadOnlyList<ConsensoSito> Consensi, Guid Stamp, bool Attivo);
public record DatiRegistrazione(string Nome, string Cognome, string Email, string? Telefono, string? CodiceFiscale, string Password, IReadOnlyDictionary<int, bool> Consensi);
public record DatiProfilo(string Nome, string Cognome, string? Telefono, string? CodiceFiscale, IReadOnlyDictionary<int, bool> Consensi);

/// <summary>Errore di validazione con messaggio destinato al cliente (400).</summary>
public class AccountNonValidoException(string message) : Exception(message);

/// <summary>
/// Utenti del sito. Il vecchio sito e' ancora in produzione sullo stesso DB: le righe dbo hanno lo stesso formato del legacy
/// (Username = Email normalizzata, date in ora locale come GETDATE(), consensi delete+insert su GlobalId, DataFine 9999-12-31).
/// </summary>
public class AccountSitoService(AssoAsteDbContext db, PasswordSito password, TokenAccessoService token, CodaEmailAccesso coda, TimeProvider clock)
{
    const int MaxEmail = 50; // dbo.Anagrafica.Username varchar(50)
    const int MaxNome = 100, MaxCognome = 100, MaxCodiceFiscale = 16, MaxTelefono = 50; // Contatto.Cellulare non ha limite nel mapping: tetto di buon senso
    static readonly DateTime FineConsenso = new(9999, 12, 31);

    static string Normalizza(string? e) => (e ?? "").Trim().ToLowerInvariant();
    DateTime Locale => clock.GetLocalNow().DateTime;

    /// <summary>Con email duplicate (il legacy non ha vincoli di unicita'): prima la riga attiva, poi Username = email, poi Id piu' basso.</summary>
    public static Task<AnagraficaLegacy?> Trova(AssoAsteDbContext db, string emailNorm, CancellationToken ct) =>
        db.AnagraficheLegacy.Where(a => a.Username!.ToLower() == emailNorm || a.Email!.ToLower() == emailNorm)
            .OrderByDescending(a => a.Attivo == true).ThenByDescending(a => a.Username!.ToLower() == emailNorm).ThenBy(a => a.Id)
            .FirstOrDefaultAsync(ct);

    public static string Indirizzo(AnagraficaLegacy u) => string.IsNullOrWhiteSpace(u.Email) ? u.Username ?? "" : u.Email;

    // Sola lettura: senza credenziale lo stamp e' Guid.Empty (il primo Imposta/conversione lo cambia: la sessione cade una volta).
    async Task<Guid> StampLettura(int id, CancellationToken ct) =>
        await db.CredenzialiSito.Where(x => x.AnagraficaId == id).Select(x => (Guid?)x.Stamp).FirstOrDefaultAsync(ct) ?? Guid.Empty;

    async Task<Guid> Stamp(int id, CancellationToken ct)
    {
        var c = await db.CredenzialiSito.FirstOrDefaultAsync(x => x.AnagraficaId == id, ct);
        if (c is null)
        {
            c = db.CredenzialiSito.Add(new CredenzialeSito { AnagraficaId = id, Hash = "" }).Entity; // segnaposto: Hash vuoto = vale il legacy
            await db.SaveChangesAsync(ct);
        }
        return c.Stamp;
    }

    async Task<UtenteSito> Utente(AnagraficaLegacy u, CancellationToken ct) => new(u.Id, u.Nome, u.Cognome, Indirizzo(u), await Stamp(u.Id, ct));

    // Token ed email li fa il worker in background: la richiesta fa lo stesso lavoro con utente esistente o no.
    void Accoda(string emailNorm, ScopoToken scopo, string codice, string percorso, string chiave) =>
        coda.Accoda(new RichiestaEmailAccesso(emailNorm, scopo, codice, percorso, chiave));

    public async Task<UtenteSito?> Login(string emailUtente, string pwd, CancellationToken ct)
    {
        var u = await Trova(db, Normalizza(emailUtente), ct);
        if (u is null) { password.ProvaFittizia(pwd); return null; }
        var esito = await password.Verifica(u, pwd, ct);
        if (esito == EsitoPassword.NonAttivo) password.ProvaFittizia(pwd); // Verifica esce subito: pareggia i tempi con l'utente inesistente
        return esito == EsitoPassword.Ok ? await Utente(u, ct) : null;
    }

    public Task RichiediMagicLink(string emailUtente, CancellationToken ct)
    {
        Accoda(Normalizza(emailUtente), ScopoToken.MagicLink, "accesso-magic-link", "Accedi", "Link.Accesso");
        return Task.CompletedTask;
    }

    public Task RichiediReset(string emailUtente, CancellationToken ct)
    {
        Accoda(Normalizza(emailUtente), ScopoToken.Reset, "password-reset", "ResetPassword", "Link.Reset");
        return Task.CompletedTask;
    }

    async Task<List<TipoConsensoLegacy>> TipiConsenso(CancellationToken ct) => await db.TipiConsenso.AsNoTracking().ToListAsync(ct);

    /// <summary>Tipi di consenso per i moduli del sito (registrazione), tutti non attivi.</summary>
    public Task<List<ConsensoSito>> Consensi(CancellationToken ct) => Consensi(_ => false, ct);

    async Task<List<ConsensoSito>> Consensi(Func<int, bool> attivo, CancellationToken ct) =>
        (await TipiConsenso(ct)).OrderBy(t => t.Id).Select(t => new ConsensoSito(t.Id, t.Descrizione, t.Obbligatorio, t.Newsletter, attivo(t.Id))).ToList();

    static void VerificaObbligatori(IEnumerable<TipoConsensoLegacy> tipi, Func<int, bool> concesso)
    {
        if (tipi.Any(t => t.Obbligatorio && !concesso(t.Id))) throw new AccountNonValidoException("Devi accettare i consensi obbligatori.");
    }

    // Controllo unico dei dati anagrafici (Registra e AggiornaProfilo); restituisce i valori puliti.
    static (string? Nome, string Cognome, string? Cf, string? Tel) VerificaDati(string? nome, string? cognome, string? cf, string? tel)
    {
        static string? Pulisci(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var (n, c, f, t) = (Pulisci(nome), Pulisci(cognome), Pulisci(cf)?.ToUpperInvariant(), Pulisci(tel));
        if (c is null) throw new AccountNonValidoException("Il cognome e' obbligatorio.");
        if (n?.Length > MaxNome) throw new AccountNonValidoException($"Il nome non puo' superare {MaxNome} caratteri.");
        if (c.Length > MaxCognome) throw new AccountNonValidoException($"Il cognome non puo' superare {MaxCognome} caratteri.");
        if (f?.Length > MaxCodiceFiscale) throw new AccountNonValidoException($"Il codice fiscale non puo' superare {MaxCodiceFiscale} caratteri.");
        if (t?.Length > MaxTelefono) throw new AccountNonValidoException($"Il telefono non puo' superare {MaxTelefono} caratteri.");
        return (n, c, f, t);
    }

    // Cerca il contatto per email; lo collega solo se libero o gia' di questo utente, altrimenti ne crea uno nuovo. I campi vuoti si completano.
    async Task<Contatto> CollegaContatto(string emailNorm, Guid gid, string? nome, string cognome, string? cf, string? tel, CancellationToken ct)
    {
        var c = await db.Contatti.Where(x => x.Email!.ToLower() == emailNorm && (x.AnagraficaGlobalId == null || x.AnagraficaGlobalId == gid))
            .OrderByDescending(x => x.AnagraficaGlobalId == gid).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (c is null)
            return db.Contatti.Add(new Contatto { Email = emailNorm, Nome = nome, Cognome = cognome, Cellulare = tel, CodiceFiscale = cf, AnagraficaGlobalId = gid }).Entity;
        c.AnagraficaGlobalId ??= gid;
        c.Nome ??= nome; c.Cognome ??= cognome; c.Cellulare ??= tel; c.CodiceFiscale ??= cf;
        return c;
    }

    public async Task Registra(DatiRegistrazione d, CancellationToken ct)
    {
        var e = Normalizza(d.Email);
        if (e.Length == 0 || !e.Contains('@') || e.Contains(' ')) throw new AccountNonValidoException("Indirizzo email non valido.");
        if (e.Length > MaxEmail) throw new AccountNonValidoException($"L'indirizzo email non puo' superare {MaxEmail} caratteri.");
        var (nome, cognome, cf, tel) = VerificaDati(d.Nome, d.Cognome, d.CodiceFiscale, d.Telefono);
        if (PasswordSito.Valida(d.Password) is { } errore) throw new AccountNonValidoException(errore);
        var tipi = await TipiConsenso(ct);
        VerificaObbligatori(tipi, id => d.Consensi.TryGetValue(id, out var v) && v);

        if (await Trova(db, e, ct) is not null)
        {
            password.ProvaFittizia(d.Password); // stesso costo (PBKDF2) del ramo "email nuova": i tempi non rivelano se l'email esiste
            Accoda(e, ScopoToken.MagicLink, "account-gia-registrato", "Accedi", "Link.Accesso");
            return;
        }

        var gid = Guid.NewGuid();
        var contatto = await CollegaContatto(e, gid, nome, cognome, cf, tel, ct);
        var a = db.AnagraficheLegacy.Add(new AnagraficaLegacy
        {
            Nome = nome, Cognome = cognome, Email = e, Username = e, CodiceFiscale = cf, Attivo = false,
            GlobalId = gid, DataCreazione = Locale, ContactId = contatto.Id,
        }).Entity;
        ScriviConsensi(gid, tipi, id => d.Consensi.TryGetValue(id, out var v) ? v : null);
        await db.SaveChangesAsync(ct);

        // Se Imposta fallisce resta un account non attivo senza credenziali: l'utente puo' usare reset o magic link.
        await password.Imposta(a, d.Password, ct);
        Accoda(e, ScopoToken.Attivazione, "account-attivazione", "ConfermaRegistrazione", "Link.Attivazione");
    }

    // Come il legacy: delete + insert per idAnagrafica = GlobalId. Non salva. Gli id non noti sono ignorati.
    void ScriviConsensi(Guid gid, IEnumerable<TipoConsensoLegacy> tipi, Func<int, bool?> valore)
    {
        db.ConsensiUtente.RemoveRange(db.ConsensiUtente.Where(c => c.IdAnagrafica == gid));
        var ora = Locale;
        foreach (var t in tipi)
            if (valore(t.Id) is { } v)
                db.ConsensiUtente.Add(new UserPrivacyLegacy { IdAnagrafica = gid, IdConsenso = t.Id, Attivo = v, DataInizio = ora, DataFine = FineConsenso });
    }

    public async Task<UtenteSito?> ConsumaToken(string tokenGrezzo, ScopoToken scopo, string? nuovaPassword, CancellationToken ct)
    {
        if (scopo == ScopoToken.Reset && PasswordSito.Valida(nuovaPassword) is { } errore) throw new AccountNonValidoException(errore); // prima di consumare
        if (await token.Consuma(tokenGrezzo, scopo, ct) is not { } id) return null;
        var u = await db.AnagraficheLegacy.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (u is null) return null;

        if (scopo == ScopoToken.Reset)
        {
            await password.Imposta(u, nuovaPassword!, ct); // cambia lo Stamp
            await token.InvalidaTutti(id, ct);
        }
        if (u.Attivo != true) { u.Attivo = true; await db.SaveChangesAsync(ct); } // il token prova il possesso dell'email
        return await Utente(u, ct);
    }

    public async Task<ProfiloSito?> Profilo(int id, CancellationToken ct)
    {
        var u = await db.AnagraficheLegacy.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (u is null) return null;
        var contatto = u.ContactId is { } cid ? await db.Contatti.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cid, ct) : null;
        var attivi = u.GlobalId is { } g
            ? (await db.ConsensiUtente.AsNoTracking().Where(c => c.IdAnagrafica == g && c.Attivo).Select(c => c.IdConsenso).ToListAsync(ct)).ToHashSet()
            : [];
        var consensi = await Consensi(attivi.Contains, ct);
        return new ProfiloSito(u.Id, u.Nome, u.Cognome, Indirizzo(u), contatto?.Cellulare, u.CodiceFiscale, consensi, await StampLettura(id, ct), u.Attivo == true);
    }

    public async Task AggiornaProfilo(int id, DatiProfilo d, CancellationToken ct)
    {
        var (nome, cognome, cf, tel) = VerificaDati(d.Nome, d.Cognome, d.CodiceFiscale, d.Telefono);
        var u = await db.AnagraficheLegacy.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new AccountNonValidoException("Utente non trovato.");
        var gid = u.GlobalId ?? throw new AccountNonValidoException("Utente senza identificativo.");

        // Consensi non indicati restano come sono: parte dallo stato attuale e applica le modifiche.
        var tipi = await TipiConsenso(ct);
        var attuali = (await db.ConsensiUtente.Where(c => c.IdAnagrafica == gid && c.Attivo).Select(c => c.IdConsenso).ToListAsync(ct)).ToHashSet();
        bool Finale(int tid) => d.Consensi.TryGetValue(tid, out var v) ? v : attuali.Contains(tid);
        VerificaObbligatori(tipi, Finale);

        u.Nome = nome; u.Cognome = cognome; u.CodiceFiscale = cf; u.DataUltimoAggiornamento = Locale;
        var contatto = u.ContactId is { } cid ? await db.Contatti.FirstOrDefaultAsync(c => c.Id == cid, ct) : null;
        if (contatto is null)
        {
            contatto = await CollegaContatto(Normalizza(Indirizzo(u)), gid, nome, cognome, cf, tel, ct);
            u.ContactId = contatto.Id;
        }
        contatto.Nome = nome; contatto.Cognome = cognome; contatto.Cellulare = tel; contatto.CodiceFiscale = cf;
        ScriviConsensi(gid, tipi, tid => Finale(tid));
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> CambiaPassword(int id, string attuale, string nuova, CancellationToken ct)
    {
        if (PasswordSito.Valida(nuova) is { } errore) throw new AccountNonValidoException(errore);
        var u = await db.AnagraficheLegacy.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (u is null || await password.Verifica(u, attuale, ct) != EsitoPassword.Ok) return false;
        await password.Imposta(u, nuova, ct);
        await token.InvalidaTutti(id, ct);
        return true;
    }
}
