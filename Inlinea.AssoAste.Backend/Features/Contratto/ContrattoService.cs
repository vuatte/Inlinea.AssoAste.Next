using System.Security.Cryptography;
using Aspose.Words;
using Aspose.Words.Fonts;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

public class ContrattoNonValidoException(string message) : Exception(message);

/// <summary>Superato = link di un invio precedente: il contratto è stato reinviato (magari con un altro metodo di pagamento).</summary>
public enum EsitoFirma { Firmato, GiaFirmato, NonValido, Superato }

public record Totali(decimal Imponibile, decimal Iva)
{
    public decimal Totale => Imponibile + Iva;
}

public record TestoContratto(string Corpo, IReadOnlyList<CampoEmailDto> Campi, bool Modificato, DateTime? ModificatoIl, string? ModificatoDa);

/// <summary>
/// Contratto e pagamento (spec 2026-11-18-contratto-pagamenti, parti 2-3 ridotte).
/// shortcut: firma simulata da un link nell'email al posto di DocuSign; da sostituire con busta + webhook quando ci sono le credenziali.
/// </summary>
public class ContrattoService(AssoAsteDbContext db, EmailService email, IncidentStateService stati, AssegnazioneService assegnazione,
    IDataProtectionProvider protezione, IHostEnvironment env, IAllegatoStorage storage)
{
    const int InAttesaAttivazione = 2;
    public const string ModelloEmail = "contratto-firma";
    public const string ModelloContabileRespinta = "contabile-respinta";
    public const long MaxContabile = 5L * 1024 * 1024;
    static readonly Dictionary<string, string> MimeContabile = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
    };
    public const string MimePdf = "application/pdf";

    ITimeLimitedDataProtector Protettore => protezione.CreateProtector("contratto.firma-simulata").ToTimeLimitedDataProtector();

    /// <summary>Licenza Aspose (stessa del legacy). Senza licenza Aspose funziona ma scrive una filigrana di valutazione nei documenti.</summary>
    public static void ImpostaLicenza(string? percorso, ILogger log)
    {
        // Se sul server manca Aptos (font di Office) meglio Arial del Times New Roman predefinito di Aspose.
        FontSettings.DefaultInstance.SubstitutionSettings.DefaultFontSubstitution.DefaultFontName = "Arial";
        if (string.IsNullOrWhiteSpace(percorso) || !File.Exists(percorso))
        {
            log.LogWarning("Licenza Aspose non trovata ({Percorso}): i contratti avranno la filigrana di valutazione", percorso);
            return;
        }
        new License().SetLicense(percorso);
    }

    /// <summary>Spec par. 10ter: prezzi IVA esclusa, IVA arrotondata a 2 decimali per riga, nessuno sconto.</summary>
    public static Totali Calcola(IEnumerable<IncidentRiga> righe)
    {
        decimal imponibile = 0, iva = 0;
        foreach (var r in righe)
        {
            var imp = r.Prezzo * r.Quantita;
            imponibile += imp;
            iva += Math.Round(imp * r.AliquotaIva / 100m, 2, MidpointRounding.AwayFromZero);
        }
        return new Totali(imponibile, iva);
    }

    public static string NomeFile(Incident i) => $"Modulo Ordine {RichiesteContract.TicketNumber(i)}.pdf";

    string Percorso(string nome) => Path.Combine(env.ContentRootPath, "Modelli", nome);

    /// <summary>Testo corrente del modello: quello salvato dallo staff o, se manca, l'originale (Modelli/Contratto.html).</summary>
    public async Task<TestoContratto> Testo(CancellationToken ct)
    {
        var m = await db.ModelliDocumento.AsNoTracking().FirstOrDefaultAsync(x => x.Codice == ModelloContratto.Codice, ct);
        var campi = ModelloContratto.Campi().Select(c => new CampoEmailDto(c.Chiave, c.Etichetta, c.Tipo, c.Esempio, c.Obbligatorio)).ToList();
        return new TestoContratto(m?.Corpo ?? MotoreEmail.Sanifica(await File.ReadAllTextAsync(Percorso("Contratto.html"), ct)),
            campi, m is not null, m?.ModificatoIl, m?.ModificatoDa);
    }

    /// <summary>Ripulisce il testo dell'editor e controlla i segnaposto; lancia con i messaggi per lo staff.</summary>
    static string Valida(string? corpo)
    {
        var pulito = MotoreEmail.Sanifica(corpo ?? "");
        var errori = MotoreEmail.ValidaCampi(ModelloContratto.Campi(), [pulito]).ToList();
        if (errori.Count > 0) throw new ContrattoNonValidoException(string.Join(" ", errori));
        return pulito;
    }

    public async Task Salva(string? corpo, string? utente, CancellationToken ct)
    {
        var pulito = Valida(corpo);
        var m = await db.ModelliDocumento.FindAsync([ModelloContratto.Codice], ct);
        if (m is null) db.ModelliDocumento.Add(m = new ModelloDocumento { Codice = ModelloContratto.Codice, Corpo = pulito });
        m.Corpo = pulito;
        m.ModificatoDa = utente;
        m.ModificatoIl = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task Ripristina(CancellationToken ct)
    {
        if (await db.ModelliDocumento.FindAsync([ModelloContratto.Codice], ct) is not { } m) return;
        db.ModelliDocumento.Remove(m);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>PDF del contratto: con la richiesta, i suoi dati; senza, i valori di esempio. <paramref name="corpo"/> sostituisce il modello salvato.</summary>
    public async Task<byte[]> Genera(Incident? i, string? corpo, CancellationToken ct)
    {
        var testo = corpo is null ? (await Testo(ct)).Corpo : Valida(corpo);
        var campi = ModelloContratto.Campi(i?.Righe);
        var html = MotoreEmail.CompilaCorpo(campi, testo, i is null ? ModelloContratto.Esempio() : ModelloContratto.Contesto(i));
        return ModelloContratto.Pdf(html, Percorso("CartaIntestata.docx"));
    }

    public async Task<Incident> Carica(Guid id, CancellationToken ct) =>
        await db.Incidenti.Include(x => x.Contatto).Include(x => x.Righe).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");

    /// <summary>Genera il contratto e lo manda al cliente con il link di firma simulata. Prima l'email: se non parte, lo stato non cambia.</summary>
    /// <param name="urlBase">Indirizzo pubblico del Backend, per il link di firma.</param>
    /// <param name="corpo">Testo modificato solo per questa richiesta (null = modello).</param>
    public async Task Invia(Guid id, MetodoPagamento metodo, string? corpo, string autore, string? account, string urlBase, CancellationToken ct)
    {
        if (!Enum.IsDefined(metodo)) throw new ContrattoNonValidoException("Metodo di pagamento non valido.");
        var i = await Carica(id, ct);
        if (i.Contratto == StatoContratto.Firmato) throw new ContrattoNonValidoException("Il contratto è già firmato.");
        if (i.StatoId != InAttesaAttivazione)
            throw new ContrattoNonValidoException("Il contratto si invia solo con la richiesta in attesa di attivazione.");
        if (Calcola(i.Righe).Totale <= 0) throw new ContrattoNonValidoException("Il totale della richiesta è zero: non c'è nulla da firmare.");

        var pdf = await Genera(i, corpo, ct);
        // Il link porta anche l'id di QUESTO invio: dopo un reinvio (es. cambio di metodo) i link precedenti non firmano più.
        var invio = new Attivita
        {
            IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Origine = OrigineAttivita.Manuale, Autore = autore, Oggetto = OggettoInvio,
        };
        var link = $"{urlBase.TrimEnd('/')}/firma-simulata/{Protettore.Protect($"{i.Id}:{invio.Id}", TimeSpan.FromDays(30))}";
        var c = await ValoriDaRichiesta.Carica(db, i.Id, CatalogoEmail.Esempio(CatalogoEmail.Trova(ModelloEmail)!), ct)
            ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        var valori = new Dictionary<string, string?>(c.Valori) { ["Link.FirmaContratto"] = link };
        var esito = await email.Invia(ModelloEmail, c with { Valori = valori, Allegati = [new AllegatoGenerato(NomeFile(i), MimePdf, pdf)], Autore = autore }, ct);
        if (!esito.Inviata) throw new ContrattoNonValidoException(esito.Avviso ?? "Email del contratto non inviata.");

        var nota = $"Metodo di pagamento: {metodo}";
        if (i.PreferenzaPagamento is { } p && p != metodo) nota += $" (il cliente aveva indicato {p})";
        if (corpo is not null) nota += "\nTesto del contratto modificato per questa richiesta.";
        i.MetodoPagamento = metodo;
        i.Contratto = StatoContratto.Inviato;
        i.AggiornatoIl = DateTime.UtcNow;
        invio.Corpo = nota;
        db.Attivita.Add(invio);
        if (account is not null) await assegnazione.Assegna(i, account, ct);
        await db.SaveChangesAsync(ct);
    }

    const string OggettoInvio = "Contratto inviato per la firma (firma simulata)";

    /// <summary>Clic del cliente sul link: fa quello che farà il webhook DocuSign "completed".</summary>
    public async Task<EsitoFirma> Firma(string token, CancellationToken ct)
    {
        Guid id, invioId;
        try
        {
            var parti = Protettore.Unprotect(token).Split(':');
            if (parti.Length != 2) return EsitoFirma.NonValido;
            (id, invioId) = (Guid.Parse(parti[0]), Guid.Parse(parti[1]));
        }
        catch (Exception e) when (e is CryptographicException or FormatException) { return EsitoFirma.NonValido; }

        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (i is null) return EsitoFirma.NonValido;
        if (i.Contratto == StatoContratto.Firmato) return EsitoFirma.GiaFirmato;
        if (i.Contratto != StatoContratto.Inviato) return EsitoFirma.NonValido;
        var ultimo = await db.Attivita.Where(a => a.IncidentId == id && a.Oggetto == OggettoInvio)
            .OrderByDescending(a => a.Data).Select(a => a.Id).FirstOrDefaultAsync(ct);
        if (ultimo != invioId) return EsitoFirma.Superato;

        i.Contratto = StatoContratto.Firmato;
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Contratto firmato dal cliente (firma simulata)", null);
        // Come la busta DocuSign con il pagamento Stripe incluso: con la carta la firma porta con sé il pagamento.
        if (i.MetodoPagamento == MetodoPagamento.Carta && i.StatoPagamento != StatoPagamento.Pagato)
        {
            i.StatoPagamento = StatoPagamento.Pagato;
            Registra(i, "Pagamento con carta ricevuto (firma simulata)", null);
        }
        await SalvaEAttiva(i, ct);
        return EsitoFirma.Firmato;
    }

    /// <summary>Pagamento arrivato per altre vie (es. bonifico): solo a contratto firmato, motivo obbligatorio.</summary>
    public async Task SegnaPagato(Guid id, string motivo, string autore, string? account, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(motivo)) throw new ContrattoNonValidoException("Il motivo è obbligatorio.");
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        if (i.Contratto != StatoContratto.Firmato) throw new ContrattoNonValidoException("Prima della firma del contratto non si registrano pagamenti.");
        if (i.StatoPagamento == StatoPagamento.Pagato) throw new ContrattoNonValidoException("La richiesta risulta già pagata.");

        i.StatoPagamento = StatoPagamento.Pagato;
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Pagamento registrato dallo staff", motivo.Trim(), autore);
        if (account is not null) await assegnazione.Assegna(i, account, ct);
        await SalvaEAttiva(i, ct);
    }

    /// <summary>
    /// Contabile del bonifico (dal sito o caricata dallo staff): resta "da verificare" finché lo staff non la conferma.
    /// Solo a contratto firmato; una nuova contabile sostituisce quella in attesa o respinta.
    /// </summary>
    /// <param name="autore">Null = caricata dal cliente sul sito.</param>
    public async Task CaricaContabile(Guid id, string nomeFile, Stream contenuto, long lunghezza, string? autore, string? account, CancellationToken ct)
    {
        var ext = Path.GetExtension(nomeFile);
        if (!MimeContabile.TryGetValue(ext, out var mime)) throw new ContrattoNonValidoException("Formato non supportato: usare PDF, JPG o PNG.");
        if (lunghezza <= 0) throw new ContrattoNonValidoException("Il file è vuoto.");
        if (lunghezza > MaxContabile) throw new ContrattoNonValidoException("Il file non può superare 5 MB.");
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        if (i.Contratto != StatoContratto.Firmato) throw new ContrattoNonValidoException("La contabile si carica dopo la firma del contratto.");
        if (i.StatoPagamento == StatoPagamento.Pagato) throw new ContrattoNonValidoException("La richiesta risulta già pagata.");
        // Il cambio di canale passa dal reinvio del contratto (prima della firma), non da una contabile caricata su una pratica "Carta".
        if (i.MetodoPagamento != MetodoPagamento.Bonifico)
            throw new ContrattoNonValidoException("La contabile si carica solo per le richieste con pagamento tramite bonifico.");

        // Nome fisso come nel sito legacy (niente nomi scelti dal cliente nello storage), con data e ora per non sovrascrivere le precedenti.
        var nome = $"ContabileBonifico_{DateTime.Now:yyyyMMdd_HHmmss}{ext.ToLowerInvariant()}";
        var a = new Attivita
        {
            IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Origine = autore is null ? OrigineAttivita.Sistema : OrigineAttivita.Manuale,
            Autore = autore ?? "Sito", Oggetto = "Contabile del bonifico caricata (da verificare)",
            Corpo = autore is null ? "Caricata dal cliente nell'area riservata." : "Caricata dallo staff.",
        };
        a.Allegati.Add(new AttivitaAllegato
        {
            AttivitaId = a.Id, NomeFile = nome, Mime = mime, Dimensione = lunghezza,
            Percorso = await storage.Salva(RichiesteContract.TicketNumber(i), nome, contenuto, ct),
        });
        db.Attivita.Add(a);
        i.StatoPagamento = StatoPagamento.ContabileDaVerificare;
        i.AggiornatoIl = DateTime.UtcNow;
        if (account is not null) await assegnazione.Assegna(i, account, ct);
        await db.SaveChangesAsync(ct);
    }

    async Task<Incident> DaVerificare(Guid id, CancellationToken ct)
    {
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        if (i.StatoPagamento != StatoPagamento.ContabileDaVerificare) throw new ContrattoNonValidoException("Non c'è una contabile da verificare.");
        return i;
    }

    /// <summary>Contabile verificata: pagato, e se il contratto è firmato la richiesta si attiva.</summary>
    public async Task ConfermaContabile(Guid id, string autore, string? account, CancellationToken ct)
    {
        var i = await DaVerificare(id, ct);
        i.StatoPagamento = StatoPagamento.Pagato;
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Contabile del bonifico confermata: pagamento registrato", null, autore);
        if (account is not null) await assegnazione.Assegna(i, account, ct);
        await SalvaEAttiva(i, ct);
    }

    /// <summary>Contabile non valida: email al cliente con il motivo (prima l'email: se non parte, lo stato non cambia).</summary>
    public async Task RespingiContabile(Guid id, string motivo, string autore, string? account, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(motivo)) throw new ContrattoNonValidoException("Il motivo è obbligatorio.");
        var i = await DaVerificare(id, ct);
        var c = await ValoriDaRichiesta.Carica(db, i.Id, CatalogoEmail.Esempio(CatalogoEmail.Trova(ModelloContabileRespinta)!), ct)
            ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        var valori = new Dictionary<string, string?>(c.Valori) { ["Contabile.Motivo"] = motivo.Trim() };
        var esito = await email.Invia(ModelloContabileRespinta, c with { Valori = valori, Autore = autore }, ct);
        if (!esito.Inviata) throw new ContrattoNonValidoException(esito.Avviso ?? "Email al cliente non inviata.");

        i.StatoPagamento = StatoPagamento.ContabileRespinta;
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Contabile del bonifico respinta", motivo.Trim(), autore);
        if (account is not null) await assegnazione.Assegna(i, account, ct);
        await db.SaveChangesAsync(ct);
    }

    void Registra(Incident i, string oggetto, string? corpo, string? autore = null) => db.Attivita.Add(new Attivita
    {
        IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Origine = autore is null ? OrigineAttivita.Sistema : OrigineAttivita.Manuale,
        Autore = autore ?? "sistema", Oggetto = oggetto, Corpo = corpo,
    });

    /// <summary>Spec par. 5: firmato + pagato → AttivazioneCompletata nello stesso salvataggio (lo stato salva anche le modifiche in sospeso).</summary>
    async Task SalvaEAttiva(Incident i, CancellationToken ct)
    {
        if (i.Contratto == StatoContratto.Firmato && i.StatoPagamento == StatoPagamento.Pagato && i.StatoId == InAttesaAttivazione)
            await stati.Applica(i.Id, "AttivazioneCompletata", "sistema", ct: ct);
        else
            await db.SaveChangesAsync(ct);
    }
}
