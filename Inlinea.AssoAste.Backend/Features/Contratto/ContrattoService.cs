using Aspose.Words;
using Aspose.Words.Fonts;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.Impostazioni;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

public class ContrattoNonValidoException(string message) : Exception(message);

/// <param name="Imponibile">Già al netto di <paramref name="Sconto"/> (lo sconto della richiesta).</param>
public record Totali(decimal Imponibile, decimal Iva, decimal Sconto = 0)
{
    public decimal Totale => Imponibile + Iva;
}

public record TestoContratto(string Corpo, IReadOnlyList<CampoEmailDto> Campi, bool Modificato, DateTime? ModificatoIl, string? ModificatoDa);

/// <summary>
/// Contratto e pagamento (spec 2026-11-18-contratto-pagamenti, parti 2-3 ridotte).
/// La firma passa da una busta DocuSign (invio e annullamento qui, esito dal webhook).
/// </summary>
public partial class ContrattoService(AssoAsteDbContext db, EmailService email, IncidentStateService stati, AssegnazioneService assegnazione,
    IHostEnvironment env, IAllegatoStorage storage, IDocuSign docusign, IStripe stripe, IOptions<StripeOptions> stripeOpt,
    ImpostazioniService impostazioni, IOptions<AccountSitoOptions> sito,
    IConfiguration cfg, ILogger<ContrattoService> log)
{
    const int InAttesaAttivazione = 2;
    public const string ModelloFirmaAssoAste = "contratto-firma-assoaste";
    public const string ModelloAvvisoStaff = "contratto-avviso-staff";
    public const string ModelloContabileRespinta = "contabile-respinta";
    public const long MaxContabile = 5L * 1024 * 1024;
    static readonly Dictionary<string, string> MimeContabile = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
    };
    public const string MimePdf = "application/pdf";
    const string BustaFirmataAnnullata = "busta firmata annullata: ";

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

    /// <summary>Importo della riga IVA esclusa: prezzo × quantità meno lo sconto percentuale, arrotondato al centesimo.</summary>
    public static decimal Netto(IncidentRiga r) => Math.Round(r.Prezzo * r.Quantita * (1 - r.Sconto / 100m), 2, MidpointRounding.AwayFromZero);

    public static Totali Calcola(Incident i) => Calcola(i.Righe, i.Sconto);

    /// <summary>
    /// Prezzi IVA esclusa, IVA arrotondata a 2 decimali per riga. Lo sconto della richiesta (euro) si ripartisce sulle righe
    /// in proporzione al loro importo, così ogni riga paga l'IVA sulla sua parte scontata (aliquote diverse, Bollo a 0).
    /// </summary>
    public static Totali Calcola(IEnumerable<IncidentRiga> righe, decimal sconto = 0)
    {
        var netti = righe.Select(r => (Importo: Netto(r), r.AliquotaIva)).ToList();
        var lordo = netti.Sum(x => x.Importo);
        sconto = Math.Clamp(sconto, 0, lordo); // le scritture lo validano; qui solo per non avere mai totali negativi
        decimal iva = 0;
        foreach (var (importo, aliquota) in netti)
        {
            var imp = lordo == 0 ? 0 : importo - sconto * importo / lordo;
            iva += Math.Round(imp * aliquota / 100m, 2, MidpointRounding.AwayFromZero);
        }
        return new Totali(lordo - sconto, iva, sconto);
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

    /// <summary>Testo del modello per modificarlo solo per una richiesta: i segnaposto restano, ma come esempio di ogni campo c'è il valore reale.</summary>
    public async Task<TestoContratto> TestoRichiesta(Guid id, CancellationToken ct)
    {
        var valori = ModelloContratto.Contesto(await Carica(id, ct)).Valori;
        var t = await Testo(ct);
        return t with { Campi = t.Campi.Select(c => c with { Esempio = valori.GetValueOrDefault(c.Chiave) ?? "" }).ToList() };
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
        var campi = ModelloContratto.Campi(i);
        var html = MotoreEmail.CompilaCorpo(campi, testo, i is null ? ModelloContratto.Esempio() : ModelloContratto.Contesto(i));
        return ModelloContratto.Pdf(html, Percorso("CartaIntestata.docx"));
    }

    public async Task<Incident> Carica(Guid id, CancellationToken ct) =>
        await db.Incidenti.Include(x => x.Contatto).Include(x => x.Righe).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");

    /// <summary>Genera il contratto e crea la busta DocuSign (l'email al cliente la spedisce DocuSign). Prima la busta: se DocuSign non risponde, lo stato non cambia.</summary>
    /// <param name="corpo">Testo modificato solo per questa richiesta (null = modello).</param>
    public async Task Invia(Guid id, MetodoPagamento metodo, string? corpo, string autore, string? account, CancellationToken ct)
    {
        if (!Enum.IsDefined(metodo)) throw new ContrattoNonValidoException("Metodo di pagamento non valido.");
        var i = await Carica(id, ct);
        // Firmato ma non ancora attivata: il reinvio è ammesso e la nuova busta sostituisce (annulla) il contratto firmato.
        if (i.StatoId != InAttesaAttivazione)
            throw new ContrattoNonValidoException("Il contratto si invia solo con la richiesta in attesa di attivazione.");
        var totale = Calcola(i).Totale;
        if (totale <= 0) throw new ContrattoNonValidoException("Il totale della richiesta è zero: non c'è nulla da firmare.");
        if (i.Contatto is not { Email: { Length: > 0 } mail } c) throw new ContrattoNonValidoException("Il cliente non ha un indirizzo email.");

        // Prima tutto il lavoro locale che può fallire, poi le chiamate a DocuSign, per ultimo il salvataggio:
        // un errore dopo CreaBusta lascerebbe una busta aperta che il DB non conosce.
        var pdf = await Genera(i, corpo, ct);
        var ctx = await ValoriDaRichiesta.Carica(db, i.Id, CatalogoEmail.Esempio(CatalogoEmail.Trova("docusign-busta")!), ct)
            ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        var valori = new Dictionary<string, string?>(ctx.Valori) { ["Documento.Nome"] = Path.GetFileNameWithoutExtension(NomeFile(i)) };
        var testo = await email.Componi("docusign-busta", ctx with { Valori = valori }, ct); // Testo = corpo HTML in testo semplice
        var nome = string.Join(' ', new[] { c.Nome ?? c.RagioneSociale, c.Cognome }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var nota = $"Metodo di pagamento: {metodo}";
        if (i.PreferenzaPagamento is { } p && p != metodo) nota += $" (il cliente aveva indicato {p})";
        if (corpo is not null) nota += "\nTesto del contratto modificato per questa richiesta.";
        if (i.Contratto == StatoContratto.Firmato)
            nota += $"\nAnnulla e sostituisce il contratto firmato in precedenza{(i.DocuSignEnvelopeId is { } f ? $" ({BustaFirmataAnnullata}{f})" : "")}.";
        var invio = new Attivita
        {
            IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Origine = OrigineAttivita.Manuale, Autore = autore,
            Oggetto = "Contratto inviato per la firma (DocuSign)", Corpo = nota,
        };
        invio.Allegati.Add(new AttivitaAllegato
        {
            AttivitaId = invio.Id, NomeFile = NomeFile(i), Mime = MimePdf, Dimensione = pdf.LongLength,
            Percorso = await storage.Salva(RichiesteContract.TicketNumber(i), NomeFile(i), new MemoryStream(pdf), ct),
        });

        var canale = await impostazioni.CanaleEmailFirma(ct); // letto prima di qualsiasi chiamata remota
        if (i.Contratto == StatoContratto.Inviato && i.DocuSignEnvelopeId is { } vecchia) await Annulla(vecchia, "Documento annullato.", ct);
        // Prima di creare la busta, non nella finestra busta creata / non salvata. Contratto nuovo: nessuna sessione Stripe del precedente resta pagabile.
        await ScadiSessioneAperta(i, ct);
        // Già pagata (es. con il link prima della firma): la busta non chiede di nuovo l'importo.
        var importo = metodo == MetodoPagamento.Carta && i.StatoPagamento != StatoPagamento.Pagato ? totale : (decimal?)null;
        string busta;
        try
        {
            busta = await docusign.CreaBusta(new BustaDaInviare(NomeFile(i), pdf, new FirmatarioBusta(c.Id, nome, mail),
                importo, RichiesteContract.TicketNumber(i), testo.Oggetto, testo.Testo, canale == CanaleEmailFirma.DocuSign), ct);
        }
        catch (DocuSignException e) { throw new ContrattoNonValidoException(e.Message); }

        invio.Corpo += $"\nBusta: {busta}";
        // Codice già pronto al ritorno dalla firma sul sito, che può precedere il webhook DocuSign.
        // Con il canale AssoAste lo stesso codice apre anche la firma (/firma/{codice}) dall'email.
        if (metodo == MetodoPagamento.CartaLink || canale == CanaleEmailFirma.AssoAste) AssicuraCodice(i);
        i.DocuSignEnvelopeId = busta;
        i.MetodoPagamento = metodo;
        i.CanaleEmailFirma = canale;
        i.Contratto = StatoContratto.Inviato;
        i.AggiornatoIl = DateTime.UtcNow;
        db.Attivita.Add(invio);
        try
        {
            if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            // La busta nuova esiste ma il DB non la conosce: la si annulla per non lasciarne due aperte.
            try { await docusign.Annulla(busta, "Invio non completato.", CancellationToken.None); }
            catch (Exception e) { log.LogError(e, "Busta {Envelope} creata ma non annullata dopo un errore di salvataggio", busta); }
            throw;
        }
        // La busta ora esiste e il DB la conosce: se l'email non parte lo stato resta Inviato e lo staff può rimandarla.
        if (canale == CanaleEmailFirma.AssoAste) await InviaEmailAssoAste(i, pdf, autore, "Busta creata ma email al cliente non inviata: usa \"Rimanda email di firma\". ", ct);
    }

    /// <summary>Email di firma spedita da AssoAste: il pulsante apre la firma (/firma/{codice}); senza DocuSign:UrlFirma porta all'area riservata.</summary>
    async Task InviaEmailAssoAste(Incident i, byte[]? pdf, string autore, string prefisso, CancellationToken ct)
    {
        var c = await ValoriDaRichiesta.Carica(db, i.Id, CatalogoEmail.Esempio(CatalogoEmail.Trova(ModelloFirmaAssoAste)!), ct)
            ?? throw new KeyNotFoundException($"Richiesta {i.Id} non trovata.");
        var areaRiservata = $"{sito.Value.UrlBase.TrimEnd('/')}/ListaTicket";
        var valori = new Dictionary<string, string?>(c.Valori)
        {
            ["Link.AreaRiservata"] = areaRiservata,
            ["Link.Firma"] = cfg["DocuSign:UrlFirma"] is { Length: > 0 } b ? $"{b.TrimEnd('/')}/{i.CodicePagamento}" : areaRiservata,
        };
        var allegati = pdf is null ? null : new[] { new AllegatoGenerato(NomeFile(i), MimePdf, pdf) };
        EsitoInvio esito;
        try { esito = await email.Invia(ModelloFirmaAssoAste, c with { Valori = valori, Allegati = allegati, Autore = autore }, ct); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Email di firma AssoAste per la pratica {Ticket} non inviata", RichiesteContract.TicketNumber(i));
            throw new ContrattoNonValidoException($"{prefisso}{e.Message}");
        }
        if (!esito.Inviata) throw new ContrattoNonValidoException($"{prefisso}{esito.Avviso ?? "invio non riuscito"}");
    }

    /// <summary>Rimanda l'email di firma sul canale usato all'invio (senza canale registrato: DocuSign). Solo con contratto inviato, in attesa e non pagato.</summary>
    public async Task RimandaEmailFirma(Guid id, string autore, string? account, CancellationToken ct)
    {
        var i = await Carica(id, ct);
        if (i.Contratto != StatoContratto.Inviato || i.DocuSignEnvelopeId is not { } busta || i.StatoId != InAttesaAttivazione || i.StatoPagamento == StatoPagamento.Pagato)
            throw new ContrattoNonValidoException("L'email di firma si rimanda solo con un contratto inviato e non ancora firmato né pagato.");
        var canale = i.CanaleEmailFirma ?? CanaleEmailFirma.DocuSign;
        if (canale == CanaleEmailFirma.DocuSign)
        {
            try { await docusign.RimandaEmail(busta, ct); }
            catch (DocuSignException e) { throw new ContrattoNonValidoException(e.Message); }
        }
        else
        {
            // Pratiche inviate prima del link diretto alla firma: il codice si salva prima dell'email, mai un link che non porta a niente.
            if (i.CodicePagamento is null)
            {
                AssicuraCodice(i);
                await db.SaveChangesAsync(ct);
            }
            await InviaEmailAssoAste(i, null, autore, "Email di firma non inviata: ", ct);
        }

        Registra(i, $"Email di firma rimandata ({canale})", null, autore);
        i.AggiornatoIl = DateTime.UtcNow;
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Annulla la busta su DocuSign; una busta già chiusa (firmata, annullata) non si può annullare ma non impedisce di procedere.</summary>
    async Task Annulla(string envelopeId, string motivo, CancellationToken ct)
    {
        try { await docusign.Annulla(envelopeId, motivo, ct); }
        catch (BustaNonAnnullabileException e) { log.LogWarning("Busta {Envelope} già chiusa, procedo comunque: {Messaggio}", envelopeId, e.Message); }
        catch (DocuSignException e) { throw new ContrattoNonValidoException(e.Message); }
    }

    /// <summary>Lo staff ritira il contratto inviato (es. dati sbagliati): la busta si annulla e il contratto torna "generato".</summary>
    public async Task AnnullaBusta(Guid id, string motivo, string autore, string? account, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(motivo)) throw new ContrattoNonValidoException("Il motivo è obbligatorio.");
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        if (i.Contratto != StatoContratto.Inviato || i.DocuSignEnvelopeId is not { } busta)
            throw new ContrattoNonValidoException("Non c'è un contratto inviato da annullare.");
        await Annulla(busta, motivo.Trim(), ct);
        await ScadiSessioneAperta(i, ct);

        i.Contratto = StatoContratto.Generato;
        i.DocuSignEnvelopeId = null;
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Busta DocuSign annullata dallo staff", motivo.Trim(), autore);
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Avviso interno ai referenti (Acquisto:DestinatariStaff). Senza destinatari si scrive solo nel log; un errore d'invio non blocca.</summary>
    public async Task AvvisaStaff(Incident i, string testo, CancellationToken ct)
    {
        if (cfg["Acquisto:DestinatariStaff"] is not { Length: > 0 } staff)
        {
            log.LogWarning("Pratica {Ticket}: Acquisto:DestinatariStaff non configurato, avviso allo staff non inviato ({Testo})", RichiesteContract.TicketNumber(i), testo);
            return;
        }
        try
        {
            var c = await ValoriDaRichiesta.Carica(db, i.Id, CatalogoEmail.Esempio(CatalogoEmail.Trova(ModelloAvvisoStaff)!), ct)
                ?? throw new KeyNotFoundException($"Richiesta {i.Id} non trovata.");
            var link = cfg["Acquisto:UrlBackOffice"] is { Length: > 0 } bo ? $"{bo.TrimEnd('/')}/#/richieste/{i.Id}" : "";
            var valori = new Dictionary<string, string?>(c.Valori) { ["Staff.Destinatari"] = staff, ["Avviso.Testo"] = testo, ["Link.SchedaRichiesta"] = link };
            await email.Invia(ModelloAvvisoStaff, c with { Valori = valori }, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException) { log.LogError(e, "Avviso allo staff per la pratica {Ticket} non inviato", RichiesteContract.TicketNumber(i)); }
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
        await ScadiSessioneAperta(i, ct); // pagata: il link Stripe aperto non serve più
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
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
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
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
        await ScadiSessioneAperta(i, ct);
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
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
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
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
        if (DaAttivare(i))
            await stati.Applica(i.Id, "AttivazioneCompletata", "sistema", ct: ct);
        else
            await db.SaveChangesAsync(ct);
    }

    static bool DaAttivare(Incident i) =>
        i.Contratto == StatoContratto.Firmato && i.StatoPagamento == StatoPagamento.Pagato && i.StatoId == InAttesaAttivazione;

    /// <summary>
    /// Webhook DocuSign e Stripe concorrenti: ognuno ha letto lo stato vecchio e salvato solo le proprie colonne.
    /// Riletta la richiesta dal DB, si attiva se ora risulta firmata e pagata.
    /// </summary>
    async Task RileggiEAttiva(Incident i, CancellationToken ct)
    {
        await db.Entry(i).ReloadAsync(ct);
        if (DaAttivare(i)) await stati.Applica(i.Id, "AttivazioneCompletata", "sistema", ct: ct);
    }
}
