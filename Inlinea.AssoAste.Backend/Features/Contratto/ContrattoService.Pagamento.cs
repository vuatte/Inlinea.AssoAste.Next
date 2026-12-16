using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

// Pagamento con link Stripe (spec 2026-12-03-pagamento-stripe): /paga crea la sessione Checkout, il webhook registra l'esito.
public partial class ContrattoService
{
    const int LunghezzaCodice = 43;
    public const string ModelloLinkPagamento = "pagamento-link";

    /// <summary>
    /// "Invia link di pagamento" (staff): contratto firmato, non pagato, richiesta in attesa. Il metodo diventa CartaLink
    /// (anche da Bonifico), il codice si genera solo se manca. Prima il salvataggio, poi l'email: se non parte, lo staff riprova.
    /// </summary>
    public async Task<string> InviaLinkPagamento(Guid id, string autore, string? account, CancellationToken ct)
    {
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        if (i.Contratto != StatoContratto.Firmato) throw new ContrattoNonValidoException("Il link di pagamento si invia dopo la firma del contratto.");
        if (i.StatoPagamento == StatoPagamento.Pagato) throw new ContrattoNonValidoException("La richiesta risulta già pagata.");
        if (i.StatoId != InAttesaAttivazione) throw new ContrattoNonValidoException("Il link di pagamento si invia solo con la richiesta in attesa di attivazione.");

        AssicuraCodice(i);
        i.MetodoPagamento = MetodoPagamento.CartaLink;
        i.AggiornatoIl = DateTime.UtcNow;
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
        await db.SaveChangesAsync(ct);
        await InviaEmailLink(i, autore, ct);
        return UrlPagamento(i);
    }

    /// <summary>
    /// Cambio del metodo dopo la firma (staff), senza email al cliente: solo Bonifico o CartaLink (la carta nella busta vale solo alla firma).
    /// Lasciando il link Stripe la sessione aperta scade; una contabile respinta non vale più per il nuovo metodo.
    /// </summary>
    public async Task CambiaMetodoPagamento(Guid id, MetodoPagamento metodo, string autore, string? account, CancellationToken ct)
    {
        if (metodo is not (MetodoPagamento.Bonifico or MetodoPagamento.CartaLink))
            throw new ContrattoNonValidoException("Dopo la firma il metodo può essere solo bonifico o carta con link di pagamento.");
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        if (i.Contratto != StatoContratto.Firmato) throw new ContrattoNonValidoException("Prima della firma il metodo si sceglie inviando o reinviando il contratto.");
        if (i.StatoPagamento == StatoPagamento.Pagato) throw new ContrattoNonValidoException("La richiesta risulta già pagata.");
        if (i.StatoPagamento == StatoPagamento.ContabileDaVerificare) throw new ContrattoNonValidoException("C'è una contabile da verificare: confermarla o respingerla prima di cambiare metodo.");
        if (i.StatoId != InAttesaAttivazione) throw new ContrattoNonValidoException("Il metodo si cambia solo con la richiesta in attesa di attivazione.");
        if (i.MetodoPagamento == metodo) return;

        if (i.MetodoPagamento == MetodoPagamento.CartaLink) await ScadiSessioneAperta(i, ct);
        if (metodo == MetodoPagamento.CartaLink) AssicuraCodice(i);
        if (i.StatoPagamento == StatoPagamento.ContabileRespinta) i.StatoPagamento = StatoPagamento.DaPagare;
        Registra(i, "Metodo di pagamento cambiato", $"Da {i.MetodoPagamento?.ToString() ?? "non impostato"} a {metodo}", autore);
        i.MetodoPagamento = metodo;
        i.AggiornatoIl = DateTime.UtcNow;
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Email "pagamento-link" al cliente e attività in timeline; lancia se l'email non parte.</summary>
    /// <param name="autore">Null = invio automatico dopo la firma.</param>
    async Task InviaEmailLink(Incident i, string? autore, CancellationToken ct)
    {
        var c = await ValoriDaRichiesta.Carica(db, i.Id, CatalogoEmail.Esempio(CatalogoEmail.Trova(ModelloLinkPagamento)!), ct)
            ?? throw new KeyNotFoundException($"Richiesta {i.Id} non trovata.");
        var valori = new Dictionary<string, string?>(c.Valori) { ["Link.Pagamento"] = UrlPagamento(i) };
        EsitoInvio esito;
        try { esito = await email.Invia(ModelloLinkPagamento, c with { Valori = valori, Autore = autore }, ct); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Email con il link di pagamento per la pratica {Ticket} non inviata", RichiesteContract.TicketNumber(i));
            throw new ContrattoNonValidoException($"Email con il link di pagamento non inviata: {e.Message}");
        }
        if (!esito.Inviata) throw new ContrattoNonValidoException($"Email con il link di pagamento non inviata: {esito.Avviso ?? "invio non riuscito"}");
        Registra(i, "Link di pagamento inviato", null, autore);
        await db.SaveChangesAsync(ct);
    }

    public static bool Pagabile(Incident i) =>
        i.StatoId == InAttesaAttivazione && i.StatoPagamento != StatoPagamento.Pagato && i.MetodoPagamento == MetodoPagamento.CartaLink
        && i.Contratto is StatoContratto.Inviato or StatoContratto.Firmato;

    public bool LinkPagamentoConfigurato => !string.IsNullOrWhiteSpace(stripeOpt.Value.UrlPagamento);

    // Senza base il link sarebbe relativo e rotto: meglio un errore chiaro allo staff (o un avviso, dal webhook DocuSign).
    public string UrlPagamento(Incident i) => LinkPagamentoConfigurato
        ? $"{stripeOpt.Value.UrlPagamento.TrimEnd('/')}/{i.CodicePagamento ?? throw new InvalidOperationException("Codice di pagamento non generato.")}"
        : throw new ContrattoNonValidoException("Link di pagamento non configurato: manca Stripe:UrlPagamento nella configurazione del Backend.");

    /// <summary>256 bit casuali in base64url (43 caratteri): non indovinabile, sicuro nell'URL.</summary>
    public static string NuovoCodice() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    internal void AssicuraCodice(Incident i) => i.CodicePagamento ??= NuovoCodice();

    internal static bool CodiceBenFormato(string? c) =>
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
        var importo = Centesimi(Calcola(i).Totale);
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
        if (importoCentesimi != Centesimi(Calcola(i).Totale))
            avvisi.Add("Importo pagato con Stripe diverso dal totale della richiesta: verificare.");
        if (i.StatoId != InAttesaAttivazione)
            avvisi.Add("Pagamento Stripe su una richiesta non più in attesa di attivazione: valutare il rimborso.");
        if (i.Contratto is not (StatoContratto.Firmato or StatoContratto.Inviato))
            avvisi.Add("Pagamento Stripe con contratto non firmato: verificare ed eventualmente rimborsare.");

        // Prima il salvataggio: se fallisce Stripe ritenta e non parte nessun avviso doppio.
        await SalvaEAttiva(i, ct);
        await RileggiEAttiva(i, ct);
        foreach (var testo in avvisi) await AvvisaStaff(i, testo, ct);
    }
}
