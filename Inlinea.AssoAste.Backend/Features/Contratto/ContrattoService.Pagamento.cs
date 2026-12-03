using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

// Pagamento con link Stripe (spec 2026-12-03-pagamento-stripe): /paga crea la sessione Checkout, il webhook registra l'esito.
public partial class ContrattoService
{
    const int LunghezzaCodice = 43;

    public static bool Pagabile(Incident i) =>
        i.StatoId == InAttesaAttivazione && i.StatoPagamento != StatoPagamento.Pagato && i.MetodoPagamento == MetodoPagamento.CartaLink
        && i.Contratto is StatoContratto.Inviato or StatoContratto.Firmato;

    public string UrlPagamento(Incident i) =>
        $"{stripeOpt.Value.UrlPagamento.TrimEnd('/')}/{i.CodicePagamento ?? throw new InvalidOperationException("Codice di pagamento non generato.")}";

    /// <summary>256 bit casuali in base64url (43 caratteri): non indovinabile, sicuro nell'URL.</summary>
    public static string NuovoCodice() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    internal void AssicuraCodice(Incident i) => i.CodicePagamento ??= NuovoCodice();

    static bool CodiceBenFormato(string? c) =>
        c is { Length: LunghezzaCodice } && c.All(x => char.IsAsciiLetterOrDigit(x) || x is '-' or '_');

    static long Centesimi(decimal euro) => (long)Math.Round(euro * 100m, MidpointRounding.AwayFromZero);

    /// <summary>
    /// URL verso cui mandare il cliente del link /paga: la pagina Stripe se la richiesta è pagabile, altrimenti l'esito sul sito.
    /// Codice inesistente e richiesta non pagabile danno la stessa risposta (nessuna informazione sull'esistenza).
    /// </summary>
    public async Task<string> AvviaPagamento(string codice, CancellationToken ct)
    {
        var baseSito = sito.Value.UrlBase.TrimEnd('/');
        string Esito(string e) => $"{baseSito}/pagamento?esito={e}";
        if (!CodiceBenFormato(codice)) return Esito("non-disponibile");

        var i = await db.Incidenti.Include(x => x.Righe).Include(x => x.Contatto).FirstOrDefaultAsync(x => x.CodicePagamento == codice, ct);
        if (i is null) return Esito("non-disponibile");
        if (i.StatoPagamento == StatoPagamento.Pagato) return Esito("gia-pagato");
        var importo = Centesimi(Calcola(i.Righe).Totale);
        if (!Pagabile(i) || importo <= 0) return Esito("non-disponibile");

        var descrizione = string.Join(", ", i.Righe.Select(r => r.Nome).Where(n => !string.IsNullOrWhiteSpace(n)));
        if (descrizione.Length == 0) descrizione = string.IsNullOrWhiteSpace(i.Titolo) ? RichiesteContract.TicketNumber(i) : i.Titolo;
        if (descrizione.Length > 250) descrizione = descrizione[..247] + "...";
        try
        {
            await ScadiSessioneAperta(i, ct);
            var s = await stripe.CreaSessione(new SessioneDaCreare(importo, descrizione, RichiesteContract.TicketNumber(i), i.Id,
                i.Contatto?.Email, Esito("completato"), Esito("annullato")), ct);
            i.StripeSessionId = s.Id;
            await db.SaveChangesAsync(ct);
            return s.Url;
        }
        catch (StripeException e)
        {
            log.LogError(e, "Link di pagamento {Codice}…: sessione Stripe non creata", codice[..6]);
            return Esito("non-disponibile");
        }
    }

    /// <summary>Fa scadere su Stripe la sessione aperta (una sola pagabile alla volta); un errore di Stripe non blocca.</summary>
    internal async Task ScadiSessioneAperta(Incident i, CancellationToken ct)
    {
        if (i.StripeSessionId is not { } id) return;
        try { await stripe.ScadiSessione(id, ct); }
        catch (StripeException e) { log.LogError(e, "Sessione Stripe {Sessione} della pratica {Ticket} non scaduta", id, RichiesteContract.TicketNumber(i)); }
        i.StripeSessionId = null;
    }

    /// <summary>
    /// Pagamento completato su Stripe (dal webhook, firma già verificata). I soldi sono arrivati: si registra sempre,
    /// con avviso allo staff nei casi anomali. Idempotente sulla sessione: Stripe può ripetere lo stesso evento.
    /// </summary>
    public async Task PagamentoStripe(string sessionId, string? paymentIntent, Guid incidentId, long importoCentesimi, CancellationToken ct)
    {
        var i = await db.Incidenti.Include(x => x.Righe).FirstOrDefaultAsync(x => x.Id == incidentId, ct);
        if (i is null)
        {
            log.LogError("Webhook Stripe: sessione {Sessione} pagata per una richiesta inesistente ({IncidentId}): verificare sulla Dashboard Stripe", sessionId, incidentId);
            return;
        }
        // "\n" finale: cs_1 non deve combaciare con cs_10.
        var riga = $"Sessione Stripe: {sessionId}\n";
        if (await db.Attivita.AnyAsync(a => a.IncidentId == i.Id && a.Corpo != null && a.Corpo.Contains(riga), ct)) return;
        var corpo = $"{riga}Payment intent: {paymentIntent ?? "-"}\nImporto: € {(importoCentesimi / 100m).ToString("N2", CultureInfo.GetCultureInfo("it-IT"))}";

        if (i.StatoPagamento == StatoPagamento.Pagato)
        {
            Registra(i, "Pagamento Stripe in eccesso", corpo);
            await db.SaveChangesAsync(ct);
            await AvvisaStaff(i, "Pagamento Stripe doppio: rimborsare dalla Dashboard Stripe.", ct);
            return;
        }

        if (i.MetodoPagamento != MetodoPagamento.CartaLink)
        {
            corpo += $"\nMetodo precedente: {i.MetodoPagamento?.ToString() ?? "non impostato"}";
            i.MetodoPagamento = MetodoPagamento.CartaLink;
        }
        i.StatoPagamento = StatoPagamento.Pagato;
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Pagamento con carta ricevuto (link Stripe)", corpo);

        var avvisi = new List<string>();
        if (importoCentesimi != Centesimi(Calcola(i.Righe).Totale))
            avvisi.Add("Importo pagato con Stripe diverso dal totale della richiesta: verificare.");
        if (i.StatoId != InAttesaAttivazione)
            avvisi.Add("Pagamento Stripe su una richiesta non più in attesa di attivazione: valutare il rimborso.");

        // Prima il salvataggio: se fallisce Stripe ritenta e non parte nessun avviso doppio.
        await SalvaEAttiva(i, ct);
        foreach (var testo in avvisi) await AvvisaStaff(i, testo, ct);
    }
}
