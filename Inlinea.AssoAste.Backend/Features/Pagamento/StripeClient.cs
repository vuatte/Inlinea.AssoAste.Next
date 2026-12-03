using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Features.Pagamento;

public class StripeClient(HttpClient http, IOptions<StripeOptions> opzioni, ILogger<StripeClient> log, TimeProvider? tempo = null) : IStripe
{
    const string Base = "https://api.stripe.com/v1";
    readonly StripeOptions _o = opzioni.Value;
    readonly TimeProvider _t = tempo ?? TimeProvider.System;

    public async Task<SessioneCreata> CreaSessione(SessioneDaCreare s, CancellationToken ct)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("mode", "payment"),
            // Solo carta: i metodi a conferma differita (SEPA, bonifico) arriverebbero come "unpaid" e il webhook non li gestisce.
            new("payment_method_types[0]", "card"),
            new("line_items[0][quantity]", "1"),
            new("line_items[0][price_data][currency]", "eur"),
            new("line_items[0][price_data][unit_amount]", s.ImportoCentesimi.ToString(CultureInfo.InvariantCulture)),
            new("line_items[0][price_data][product_data][name]", s.Descrizione),
            new("client_reference_id", s.IncidentId.ToString()),
            new("metadata[incidentId]", s.IncidentId.ToString()),
            new("metadata[ticket]", s.Ticket),
            new("success_url", s.SuccessUrl),
            new("cancel_url", s.CancelUrl),
            // Stripe accetta al massimo 24 h: 23 h lasciano margine allo scarto d'orologio tra noi e Stripe.
            new("expires_at", (_t.GetUtcNow().ToUnixTimeSeconds() + 82800).ToString(CultureInfo.InvariantCulture)),
        };
        if (!string.IsNullOrWhiteSpace(s.Email)) form.Add(new("customer_email", s.Email));

        var (stato, testo) = await Invia($"{Base}/checkout/sessions", form, Guid.NewGuid().ToString(), ct);
        if (!stato.IsSuccess()) throw Errore(stato, testo);
        var r = Leggi(testo);
        var id = r?["id"]?.GetValue<string>();
        var url = r?["url"]?.GetValue<string>();
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(url)) throw new StripeException("Stripe non ha restituito la sessione di pagamento.");
        return new SessioneCreata(id, url);
    }

    public async Task ScadiSessione(string sessionId, CancellationToken ct)
    {
        var (stato, testo) = await Invia($"{Base}/checkout/sessions/{Uri.EscapeDataString(sessionId)}/expire", [], null, ct);
        if (stato.IsSuccess()) return;
        // 400: sessione gia' scaduta o completata, niente da fare.
        if (stato == HttpStatusCode.BadRequest)
        {
            log.LogInformation("Sessione Stripe {Sessione} non scadibile (gia' scaduta o completata).", sessionId);
            return;
        }
        throw Errore(stato, testo);
    }

    async Task<(HttpStatusCode Stato, string Testo)> Invia(string url, List<KeyValuePair<string, string>> form, string? idempotenza, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_o.SecretKey)) throw new StripeException("Stripe non configurato (chiave segreta mancante).");
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _o.SecretKey);
        if (idempotenza != null) req.Headers.Add("Idempotency-Key", idempotenza);
        try
        {
            using var res = await http.SendAsync(req, ct);
            return (res.StatusCode, await res.Content.ReadAsStringAsync(ct));
        }
        catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new StripeException("Stripe non raggiungibile.", e);
        }
    }

    static JsonNode? Leggi(string testo)
    {
        try { return JsonNode.Parse(testo); } catch (Exception) { return null; }
    }

    // Il messaggio contiene solo stato HTTP e error.message di Stripe: mai chiavi o corpo grezzo.
    static StripeException Errore(HttpStatusCode stato, string testo)
    {
        string? m = null;
        try { m = Leggi(testo)?["error"]?["message"]?.GetValue<string>(); } catch (Exception) { }
        return new StripeException($"Stripe ha risposto {(int)stato}{(m == null ? "" : ": " + m)}.");
    }
}

static class StripeStatoExt
{
    public static bool IsSuccess(this HttpStatusCode s) => (int)s is >= 200 and < 300;
}
