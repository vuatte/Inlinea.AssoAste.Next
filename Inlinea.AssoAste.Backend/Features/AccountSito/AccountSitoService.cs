using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.AccountSito;

public record UtenteSito(int Id, string? Nome, string? Cognome, string Email, Guid Stamp);
public record ConsensoSito(int Id, string Descrizione, bool Obbligatorio, bool Attivo);
public record ProfiloSito(int Id, string? Nome, string? Cognome, string Email, string? Telefono, string? CodiceFiscale, IReadOnlyList<ConsensoSito> Consensi, Guid Stamp, bool Attivo);
public record DatiRegistrazione(string Nome, string Cognome, string Email, string? Telefono, string? CodiceFiscale, string Password, IReadOnlyDictionary<int, bool> Consensi);
public record DatiProfilo(string Nome, string Cognome, string? Telefono, string? CodiceFiscale, IReadOnlyDictionary<int, bool> Consensi);

/// <summary>Errore di validazione con messaggio destinato al cliente (400).</summary>
public class AccountNonValidoException(string message) : Exception(message);

/// <summary>
/// Utenti del sito. Il vecchio sito e' ancora in produzione sullo stesso DB: le righe dbo hanno lo stesso formato del legacy
/// (Username = Email normalizzata, date in ora locale come GETDATE(), consensi delete+insert su GlobalId, DataFine 9999-12-31).
/// </summary>
public class AccountSitoService(AssoAsteDbContext db, PasswordSito password, TokenAccessoService token, EmailService email,
    IOptions<AccountSitoOptions> opzioni, TimeProvider clock)
{
    const int MaxEmail = 50; // dbo.Anagrafica.Username varchar(50)
    const int MaxInvii = 3;
    static readonly TimeSpan FinestraInvii = TimeSpan.FromMinutes(15);
    static readonly DateTime FineConsenso = new(9999, 12, 31);

    static string Normalizza(string? e) => (e ?? "").Trim().ToLowerInvariant();
    DateTime Locale => clock.GetLocalNow().DateTime;

    Task<AnagraficaLegacy?> Trova(string emailNorm, CancellationToken ct) =>
        db.AnagraficheLegacy.FirstOrDefaultAsync(a => a.Username!.ToLower() == emailNorm || a.Email!.ToLower() == emailNorm, ct);

    static string Indirizzo(AnagraficaLegacy u) => u.Email ?? u.Username ?? "";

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

    string Link(string percorso, string t)
    {
        var baseUrl = opzioni.Value.UrlBase.TrimEnd('/');
        if (baseUrl.Length == 0) throw new InvalidOperationException("Sito:UrlBase non configurato.");
        return $"{baseUrl}/Account/{percorso}?token={t}";
    }

    Task Invia(string codice, string destinatario, string chiaveLink, string link, CancellationToken ct) =>
        email.Invia(codice, new ContestoEmail(
            new Dictionary<string, string?> { ["Utente.Email"] = destinatario, [chiaveLink] = link },
            new Dictionary<string, IReadOnlyList<RigaElenco>>()), ct);

    // Limite di invii per indirizzo; false = limite raggiunto (silenzioso verso il chiamante).
    async Task<bool> PuoInviare(AnagraficaLegacy u, CancellationToken ct) =>
        await token.EmessiDal(u.Id, clock.GetUtcNow().UtcDateTime - FinestraInvii, ct) < MaxInvii;

    // Risposte identiche se l'utente esiste o no: un errore di invio viene solo loggato (mai token o link nel log).
    async Task InviaSenzaRivelare(AnagraficaLegacy u, ScopoToken scopo, string codice, string percorso, string chiave, CancellationToken ct)
    {
        if (!await PuoInviare(u, ct)) return;
        var t = await token.Emetti(u.Id, scopo, ct);
        try { await Invia(codice, Indirizzo(u), chiave, Link(percorso, t), ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { Log.Error(ex, "Invio email {Codice} non riuscito", codice); }
    }

    public async Task<UtenteSito?> Login(string emailUtente, string pwd, CancellationToken ct)
    {
        var u = await Trova(Normalizza(emailUtente), ct);
        if (u is null) return null;
        return await password.Verifica(u, pwd, ct) == EsitoPassword.Ok ? await Utente(u, ct) : null;
    }

    public async Task RichiediMagicLink(string emailUtente, CancellationToken ct)
    {
        var u = await Trova(Normalizza(emailUtente), ct);
        if (u is not null) await InviaSenzaRivelare(u, ScopoToken.MagicLink, "accesso-magic-link", "Accedi", "Link.Accesso", ct);
    }

    public async Task RichiediReset(string emailUtente, CancellationToken ct)
    {
        var u = await Trova(Normalizza(emailUtente), ct);
        if (u is not null) await InviaSenzaRivelare(u, ScopoToken.Reset, "password-reset", "ResetPassword", "Link.Reset", ct);
    }

    async Task<List<TipoConsensoLegacy>> TipiConsenso(CancellationToken ct) => await db.TipiConsenso.AsNoTracking().ToListAsync(ct);

    static void VerificaObbligatori(IEnumerable<TipoConsensoLegacy> tipi, Func<int, bool> concesso)
    {
        if (tipi.Any(t => t.Obbligatorio && !concesso(t.Id))) throw new AccountNonValidoException("Devi accettare i consensi obbligatori.");
    }

    static void VerificaNominativo(string? cognome)
    {
        if (string.IsNullOrWhiteSpace(cognome)) throw new AccountNonValidoException("Il cognome e' obbligatorio.");
    }

    public async Task Registra(DatiRegistrazione d, CancellationToken ct)
    {
        var e = Normalizza(d.Email);
        if (e.Length == 0 || !e.Contains('@') || e.Contains(' ')) throw new AccountNonValidoException("Indirizzo email non valido.");
        if (e.Length > MaxEmail) throw new AccountNonValidoException($"L'indirizzo email non puo' superare {MaxEmail} caratteri.");
        VerificaNominativo(d.Cognome);
        if (PasswordSito.Valida(d.Password) is { } errore) throw new AccountNonValidoException(errore);
        var tipi = await TipiConsenso(ct);
        VerificaObbligatori(tipi, id => d.Consensi.TryGetValue(id, out var v) && v);

        var esistente = await Trova(e, ct);
        if (esistente is not null)
        {
            // Nessuna modifica ai dati esistenti e risposta identica a una registrazione nuova.
            await InviaSenzaRivelare(esistente, ScopoToken.MagicLink, "account-gia-registrato", "Accedi", "Link.Accesso", ct);
            return;
        }

        var gid = Guid.NewGuid();
        var nome = string.IsNullOrWhiteSpace(d.Nome) ? null : d.Nome.Trim();
        var cognome = d.Cognome.Trim();
        var cf = string.IsNullOrWhiteSpace(d.CodiceFiscale) ? null : d.CodiceFiscale.Trim().ToUpperInvariant();
        var tel = string.IsNullOrWhiteSpace(d.Telefono) ? null : d.Telefono.Trim();

        var contatto = await db.Contatti.FirstOrDefaultAsync(c => c.Email!.ToLower() == e, ct);
        if (contatto is null)
            db.Contatti.Add(contatto = new Contatto { Email = e, Nome = nome, Cognome = cognome, Cellulare = tel, CodiceFiscale = cf, AnagraficaGlobalId = gid });
        else
        {
            contatto.AnagraficaGlobalId ??= gid; // se e' gia' collegato a un'altra anagrafica non lo si toglie
            contatto.Nome ??= nome; contatto.Cognome ??= cognome; contatto.Cellulare ??= tel; contatto.CodiceFiscale ??= cf;
        }

        var a = db.AnagraficheLegacy.Add(new AnagraficaLegacy
        {
            Nome = nome, Cognome = cognome, Email = e, Username = e, CodiceFiscale = cf, Attivo = false,
            GlobalId = gid, DataCreazione = Locale, ContactId = contatto.Id,
        }).Entity;
        ScriviConsensi(gid, tipi, id => d.Consensi.TryGetValue(id, out var v) ? v : null);
        await db.SaveChangesAsync(ct);

        // Se Imposta fallisce resta un account non attivo senza credenziali: l'utente puo' usare reset o magic link.
        await password.Imposta(a, d.Password, ct);
        var t = await token.Emetti(a.Id, ScopoToken.Attivazione, ct);
        await Invia("account-attivazione", e, "Link.Attivazione", Link("ConfermaRegistrazione", t), ct);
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
        var consensi = (await TipiConsenso(ct)).OrderBy(t => t.Id).Select(t => new ConsensoSito(t.Id, t.Descrizione, t.Obbligatorio, attivi.Contains(t.Id))).ToList();
        return new ProfiloSito(u.Id, u.Nome, u.Cognome, Indirizzo(u), contatto?.Cellulare, u.CodiceFiscale, consensi, await Stamp(id, ct), u.Attivo == true);
    }

    public async Task AggiornaProfilo(int id, DatiProfilo d, CancellationToken ct)
    {
        VerificaNominativo(d.Cognome);
        var u = await db.AnagraficheLegacy.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new AccountNonValidoException("Utente non trovato.");
        var nome = string.IsNullOrWhiteSpace(d.Nome) ? null : d.Nome.Trim();
        var cognome = d.Cognome.Trim();
        var cf = string.IsNullOrWhiteSpace(d.CodiceFiscale) ? null : d.CodiceFiscale.Trim().ToUpperInvariant();
        var tel = string.IsNullOrWhiteSpace(d.Telefono) ? null : d.Telefono.Trim();

        // Consensi non indicati restano come sono: parte dallo stato attuale e applica le modifiche.
        var tipi = await TipiConsenso(ct);
        var gid = u.GlobalId ?? throw new AccountNonValidoException("Utente senza identificativo.");
        var attuali = (await db.ConsensiUtente.Where(c => c.IdAnagrafica == gid && c.Attivo).Select(c => c.IdConsenso).ToListAsync(ct)).ToHashSet();
        bool Finale(int tid) => d.Consensi.TryGetValue(tid, out var v) ? v : attuali.Contains(tid);
        VerificaObbligatori(tipi, Finale);

        u.Nome = nome; u.Cognome = cognome; u.CodiceFiscale = cf; u.DataUltimoAggiornamento = Locale;
        var contatto = u.ContactId is { } cid ? await db.Contatti.FirstOrDefaultAsync(c => c.Id == cid, ct) : null;
        if (contatto is null)
        {
            db.Contatti.Add(contatto = new Contatto { Email = Indirizzo(u), AnagraficaGlobalId = gid });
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
