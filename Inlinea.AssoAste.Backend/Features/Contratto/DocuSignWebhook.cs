using System.Text.Json;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

public record EventoBusta(string Evento, string EnvelopeId, string? MotivoRifiuto, string? StatoPagamento);

/// <summary>Webhook DocuSign Connect (JSON SIM): anonimo, autenticato dalla firma HMAC del corpo.</summary>
public static class DocuSignWebhook
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/webhooks/docusign", RiceviAsync).AllowAnonymous().RequireRateLimiting(EndpointAnonimi.PolicyWebhook);

    public static async Task<IResult> RiceviAsync(HttpRequest req, AssoAsteDbContext db, ContrattoService svc,
        IOptions<DocuSignOptions> opt, ILogger<ContrattoService> log, CancellationToken ct)
    {
        if (await EndpointAnonimi.LeggiCorpo(req, ct) is not { } corpo) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        var firme = req.Headers.Where(h => h.Key.StartsWith("X-DocuSign-Signature-", StringComparison.OrdinalIgnoreCase)).SelectMany(h => h.Value.OfType<string>());
        if (!DocuSignHmac.Valida(corpo, firme, opt.Value.HmacKey))
        {
            // Solo i nomi delle intestazioni DocuSign (mai i valori): distingue "firma assente" da "chiave diversa".
            var intestazioni = string.Join(", ", req.Headers.Keys.Where(k => k.StartsWith("X-DocuSign", StringComparison.OrdinalIgnoreCase)));
            log.LogWarning("Webhook DocuSign: firma HMAC non valida (da {Ip}; intestazioni DocuSign: {Intestazioni}; corpo {Byte} byte)",
                req.HttpContext.Connection.RemoteIpAddress, intestazioni.Length > 0 ? intestazioni : "nessuna", corpo.Length);
            return Results.Unauthorized();
        }

        if (Leggi(corpo) is not { } e)
        {
            log.LogError("Webhook DocuSign: payload con firma valida ma non riconosciuto");
            return Results.Ok();
        }
        if (e.Evento != "envelope-completed" && !await db.Incidenti.AnyAsync(x => x.DocuSignEnvelopeId == e.EnvelopeId, ct))
        {
            log.LogWarning("Webhook DocuSign: nessuna richiesta per la busta {Envelope} ({Evento}), ignorato", e.EnvelopeId, e.Evento);
            return Results.Ok();
        }
        // Un errore qui diventa 500 e DocuSign ritenta.
        switch (e.Evento)
        {
            case "envelope-completed": await svc.BustaCompletata(e.EnvelopeId, e.StatoPagamento, ct); break;
            case "envelope-declined" or "recipient-declined": await svc.BustaRifiutata(e.EnvelopeId, e.MotivoRifiuto, ct); break;
        }
        return Results.Ok();
    }

    /// <summary>Null = payload non riconosciuto (JSON malformato, evento o busta mancanti).</summary>
    public static EventoBusta? Leggi(ReadOnlySpan<byte> json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json.ToArray());
            var r = doc.RootElement;
            var data = Figlio(r, "data");
            if (Testo(Figlio(r, "event")) is not { Length: > 0 } ev || Testo(Figlio(data, "envelopeId")) is not { Length: > 0 } id) return null;
            string? motivo = null, pagamento = null;
            if (Figlio(Figlio(Figlio(data, "envelopeSummary"), "recipients"), "signers") is { ValueKind: JsonValueKind.Array } firmatari)
                foreach (var s in firmatari.EnumerateArray())
                {
                    motivo ??= Testo(Figlio(s, "declinedReason"));
                    if (Figlio(s, "tabs") is { ValueKind: JsonValueKind.Object } tabs && Figlio(tabs, "formulaTabs") is { ValueKind: JsonValueKind.Array } formule)
                        foreach (var f in formule.EnumerateArray()) pagamento ??= Testo(Figlio(Figlio(f, "paymentDetails"), "status"));
                }
            return new EventoBusta(ev, id, motivo, pagamento);
        }
        catch (JsonException) { return null; }
    }

    static JsonElement Figlio(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) ? v : default;

    static string? Testo(JsonElement e) => e.ValueKind == JsonValueKind.String ? e.GetString() : null;
}
