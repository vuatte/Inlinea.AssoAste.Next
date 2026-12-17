using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Email;

public record EsitoInvio(bool Inviata, string? Avviso, IReadOnlyList<string> Destinatari);

/// <summary>Unico punto di invio delle email: testo dal DB, dirottamento di test, copia nascosta generale, allegati, timeline.</summary>
public class EmailService(AssoAsteDbContext db, IEmailTrasporto trasporto, IAllegatoStorage storage, IOptions<EmailOptions> opzioni, IHostEnvironment env)
{
    readonly EmailOptions _o = opzioni.Value;

    public static TestoEmail TestoDa(ModelloEmail m) =>
        new(m.MittenteIndirizzo, m.MittenteNome, m.RispondiA, m.A, m.Cc, m.Ccn, m.CcnGenerale, m.UnaPerDestinatario, m.Oggetto, m.Corpo);

    public static void Applica(ModelloEmail m, TestoEmail t)
    {
        m.MittenteIndirizzo = t.MittenteIndirizzo; m.MittenteNome = t.MittenteNome; m.RispondiA = t.RispondiA;
        m.A = t.A; m.Cc = t.Cc; m.Ccn = t.Ccn; m.CcnGenerale = t.CcnGenerale; m.UnaPerDestinatario = t.UnaPerDestinatario;
        m.Oggetto = t.Oggetto; m.Corpo = t.Corpo;
    }

    static DefinizioneEmail Definizione(string codice) =>
        CatalogoEmail.Trova(codice) ?? throw new ArgumentException($"Modello email «{codice}» sconosciuto.", nameof(codice));

    async Task<ModelloEmail> Modello(string codice, CancellationToken ct) =>
        await db.ModelliEmail.Include(m => m.Allegati).FirstOrDefaultAsync(m => m.Codice == codice, ct)
        ?? throw new InvalidOperationException($"Modello «{codice}» non presente: riavviare il Backend per il seed.");

    /// <param name="bozza">Testo modificato dall'operatore (corpo sanificato); null = testo salvato.</param>
    public async Task<EsitoInvio> Invia(string codice, ContestoEmail c, CancellationToken ct = default, TestoEmail? bozza = null)
    {
        var d = Definizione(codice);
        var m = await Modello(codice, ct);
        if (!m.Attivo)
        {
            Log.Warning("Modello email {Codice} disattivato: email non inviata", codice);
            return new EsitoInvio(false, $"Modello «{d.Nome}» disattivato: email non inviata", []);
        }

        var e = MotoreEmail.Componi(d, bozza is null ? TestoDa(m) : bozza with { Corpo = MotoreEmail.Sanifica(bozza.Corpo) }, c);
        if (m.CcnGenerale) e = e with { Ccn = [.. e.Ccn, .. MotoreEmail.Indirizzi(_o.CcnGenerale)] };
        var allegati = await Allegati(d, m, c, ct);
        var invii = (m.UnaPerDestinatario ? e.A.Select(a => e with { A = [a] }) : [e]).Select(Dirotta).ToList();

        try
        {
            foreach (var x in invii) await trasporto.Invia(new MessaggioEmail(x, allegati), ct);
        }
        catch (Exception ex)
        {
            await Registra(c.IncidentId, i => new Attivita
            {
                IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Origine = OrigineAttivita.Sistema, Autore = c.Autore ?? "Sistema",
                Oggetto = "Invio email non riuscito", Corpo = $"{d.Nome}: {ex.Message}",
            }, [], ct);
            throw;
        }

        var destinatari = invii.SelectMany(x => x.A.Concat(x.Cc)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        await Registra(c.IncidentId, i => new Attivita
        {
            IncidentId = i.Id, Tipo = TipoAttivita.Email, Direzione = DirezioneAttivita.Uscita, Origine = OrigineAttivita.Sistema,
            // HTML del modello: la scheda lo mostra formattato (iframe isolato); l'anteprima in timeline ne estrae il testo.
            Autore = c.Autore ?? "Sistema", Oggetto = e.Oggetto,
            Corpo = e.Html + "<hr><p>Destinatari: " + System.Net.WebUtility.HtmlEncode(string.Join(", ", destinatari)) + "</p>",
        }, allegati, ct);
        return new EsitoInvio(true, null, destinatari);
    }

    public async Task<TestoEmail> TestoSalvato(string codice, CancellationToken ct) => TestoDa(await Modello(codice, ct));

    /// <summary>Oggetto e corpo (senza impaginazione) col testo salvato, per l'editor dell'operatore.</summary>
    public async Task<(string Oggetto, string Corpo, bool Attivo)> Precompila(string codice, ContestoEmail c, CancellationToken ct)
    {
        var d = Definizione(codice);
        var m = await Modello(codice, ct);
        return (MotoreEmail.Componi(d, TestoDa(m), c).Oggetto, MotoreEmail.CompilaCorpo(d.Campi, m.Corpo, c), m.Attivo);
    }

    /// <summary>Solo composizione (es. email della busta DocuSign, spedita da DocuSign): niente invio, dirottamento, timeline.</summary>
    public async Task<EmailComposta> Componi(string codice, ContestoEmail c, CancellationToken ct = default) =>
        MotoreEmail.Componi(Definizione(codice), TestoDa(await Modello(codice, ct)), c);

    /// <param name="bozza">Testo non ancora salvato dall'editor; null = testo salvato.</param>
    public async Task<EmailComposta> Anteprima(string codice, TestoEmail? bozza, ContestoEmail c, CancellationToken ct = default) =>
        MotoreEmail.Componi(Definizione(codice), await Testo(codice, bozza, ct), c);

    /// <summary>Invio di prova all'indirizzo scelto dall'operatore: niente Cc/Ccn, niente timeline, oggetto con prefisso [PROVA].</summary>
    public async Task<EsitoInvio> InviaProva(string codice, TestoEmail? bozza, ContestoEmail c, string indirizzo, CancellationToken ct = default)
    {
        var d = Definizione(codice);
        var m = await Modello(codice, ct);
        var e = MotoreEmail.Componi(d, await Testo(codice, bozza, ct), c);
        e = e with { A = [indirizzo.Trim()], Cc = [], Ccn = [], Oggetto = "[PROVA] " + e.Oggetto };
        await trasporto.Invia(new MessaggioEmail(e, await Allegati(d, m, c, ct)), ct);
        return new EsitoInvio(true, null, e.A);
    }

    async Task<TestoEmail> Testo(string codice, TestoEmail? bozza, CancellationToken ct) =>
        bozza is null ? TestoDa(await Modello(codice, ct)) : bozza with { Corpo = MotoreEmail.Sanifica(bozza.Corpo) };

    EmailComposta Dirotta(EmailComposta e)
    {
        if (!(_o.Test.Attivo ?? !env.IsProduction())) return e;
        var test = MotoreEmail.Indirizzi(_o.Test.A);
        if (test.Count == 0) throw new InvalidOperationException("Dirottamento di test attivo ma Email:Test:A vuoto.");
        return _o.Test.IncludiReali
            ? e with { A = test.Concat(e.A).Distinct(StringComparer.OrdinalIgnoreCase).ToList() }
            : e with { A = test, Cc = [], Ccn = [] };
    }

    async Task<IReadOnlyList<AllegatoGenerato>> Allegati(DefinizioneEmail d, ModelloEmail m, ContestoEmail c, CancellationToken ct)
    {
        var lista = new List<AllegatoGenerato>();
        foreach (var a in m.Allegati)
        {
            try
            {
                await using var s = storage.Apri(a.Percorso);
                using var ms = new MemoryStream();
                await s.CopyToAsync(ms, ct);
                lista.Add(new AllegatoGenerato(a.NomeFile, a.Mime ?? "application/octet-stream", ms.ToArray()));
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                throw new InvalidOperationException($"Allegato «{a.NomeFile}» del modello «{d.Nome}» non trovato.", ex);
            }
        }
        return [.. lista, .. c.Allegati ?? []];
    }

    async Task Registra(Guid? incidentId, Func<Incident, Attivita> crea, IReadOnlyList<AllegatoGenerato> allegati, CancellationToken ct)
    {
        if (incidentId is not { } id || await db.Incidenti.FindAsync([id], ct) is not { } i) return;
        var a = crea(i);
        var ticket = RichiesteContract.TicketNumber(i);
        foreach (var x in allegati)
            a.Allegati.Add(new AttivitaAllegato
            {
                AttivitaId = a.Id, NomeFile = x.NomeFile, Mime = x.Mime, Dimensione = x.Contenuto.LongLength,
                Percorso = await storage.Salva(ticket, x.NomeFile, new MemoryStream(x.Contenuto), ct),
            });
        db.Attivita.Add(a);
        await db.SaveChangesAsync(ct);
    }
}
