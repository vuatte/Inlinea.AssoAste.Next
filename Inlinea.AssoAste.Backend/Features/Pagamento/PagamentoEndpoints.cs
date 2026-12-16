using System.Text.Json;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Features.Pagamento;

/// <summary>Endpoint anonimi dei link nelle email al cliente (/paga, /firma) e webhook Stripe (autenticato dalla firma).</summary>
public static class PagamentoEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/paga/{codice}", PagaAsync).AllowAnonymous().RequireRateLimiting(EndpointAnonimi.PolicyPaga);
        app.MapGet("/firma/{codice}", FirmaAsync).AllowAnonymous().RequireRateLimiting(EndpointAnonimi.PolicyFirma);
        app.MapPost("/webhooks/stripe", WebhookAsync).AllowAnonymous().RequireRateLimiting(EndpointAnonimi.PolicyWebhook);
    }

    /// <summary>Path per i log delle richieste: il codice di /paga e /firma vale come credenziale, se ne tengono i primi 6 caratteri.</summary>
    public static string PathPerLog(string path)
    {
        foreach (var prefisso in new[] { "/paga/", "/firma/" })
        {
            var k = path.IndexOf(prefisso, StringComparison.OrdinalIgnoreCase); // anche sotto un'applicazione IIS (/backend/paga/...)
            if (k >= 0) return path.Length <= k + prefisso.Length + 6 ? path : path[..(k + prefisso.Length + 6)] + "…";
        }
        return path;
    }

    /// <summary>303 verso un URL costruito dal Backend (Stripe o pagina esito del sito), mai preso dalla richiesta.</summary>
    public static async Task<IResult> PagaAsync(string codice, HttpResponse res, ContrattoService svc, CancellationToken ct) =>
        Vai(res, await svc.AvviaPagamento(codice, ct));

    /// <summary>303 verso la firma DocuSign (URL creato ora, dura pochi minuti) o la pagina esito del sito.</summary>
    public static async Task<IResult> FirmaAsync(string codice, HttpResponse res, PraticheSitoService svc, CancellationToken ct) =>
        Vai(res, await svc.AvviaFirma(codice, ct));

    static IResult Vai(HttpResponse res, string url)
    {
        res.Headers.CacheControl = "no-store";
        res.Headers.Location = url;
        return Results.StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>Solo checkout.session.completed pagato; tutto il resto 200 ignorato. Un errore interno diventa 500 e Stripe ritenta.</summary>
    public static async Task<IResult> WebhookAsync(HttpRequest req, ContrattoService svc, IOptions<StripeOptions> opt, TimeProvider tempo,
        ILogger<ContrattoService> log, CancellationToken ct)
    {
        if (await EndpointAnonimi.LeggiCorpo(req, ct) is not { } corpo) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        // Firma sui byte grezzi, prima di qualsiasi parsing.
        if (!StripeFirma.Valida(corpo, req.Headers["Stripe-Signature"], opt.Value.WebhookSecret, tempo.GetUtcNow()))
        {
            log.LogWarning("Webhook Stripe: firma non valida (da {Ip}; corpo {Byte} byte)", req.HttpContext.Connection.RemoteIpAddress, corpo.Length);
            return Results.BadRequest();
        }

        try
        {
            using var doc = JsonDocument.Parse(corpo);
            var r = doc.RootElement;
            if (Testo(Figlio(r, "type")) != "checkout.session.completed") return Results.Ok();
            var o = Figlio(Figlio(r, "data"), "object");
            var sessione = Testo(Figlio(o, "id"));
            if (Testo(Figlio(o, "payment_status")) is var statoPagamento and not "paid")
            {
                // Non dovrebbe accadere (Checkout solo carta): se succede lo staff deve vederlo, i soldi potrebbero arrivare dopo.
                log.LogWarning("Webhook Stripe: sessione {Sessione} completata con payment_status {StatoPagamento}: nessun pagamento registrato, verificare sulla Dashboard Stripe",
                    sessione, statoPagamento);
                return Results.Ok();
            }
            var importo = Figlio(o, "amount_total");
            if (sessione is not { Length: > 0 } || importo.ValueKind != JsonValueKind.Number || !importo.TryGetInt64(out var centesimi)
                || !Guid.TryParse(Testo(Figlio(Figlio(o, "metadata"), "incidentId")), out var incidentId))
            {
                log.LogError("Webhook Stripe: sessione {Sessione} pagata ma senza id, importo o metadata.incidentId: verificare sulla Dashboard Stripe", sessione);
                return Results.Ok();
            }
            await svc.PagamentoStripe(sessione, Testo(Figlio(o, "payment_intent")), incidentId, centesimi, ct);
            return Results.Ok();
        }
        catch (JsonException)
        {
            log.LogError("Webhook Stripe: payload con firma valida ma non riconosciuto");
            return Results.Ok();
        }
    }

    static JsonElement Figlio(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) ? v : default;

    static string? Testo(JsonElement e) => e.ValueKind == JsonValueKind.String ? e.GetString() : null;
}
