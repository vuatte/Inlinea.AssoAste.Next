using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Inlinea.AssoAste.Backend.Security;

/// <summary>Protezioni comuni degli endpoint anonimi (/paga, /firma, webhook): limite di frequenza per IP e corpo con dimensione massima.</summary>
public static class EndpointAnonimi
{
    public const string PolicyPaga = "paga";
    public const string PolicyFirma = "firma"; // limite proprio: chi paga non consuma i tentativi di chi firma dallo stesso IP (NAT)
    public const string PolicyWebhook = "webhook";
    public const int MaxCorpoWebhook = 256 * 1024;

    /// <summary>
    /// Partizione per Connection.RemoteIpAddress: con IIS in-process è già l'IP del client.
    /// Non si legge X-Forwarded-For (falsificabile); se un domani c'è un proxy davanti va configurato UseForwardedHeaders con KnownProxies.
    /// </summary>
    public static void AggiungiLimiti(IServiceCollection s) => s.AddRateLimiter(o =>
    {
        o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        o.AddPolicy(PolicyPaga, ctx => PerIp(ctx, 10));
        o.AddPolicy(PolicyFirma, ctx => PerIp(ctx, 10));
        o.AddPolicy(PolicyWebhook, ctx => PerIp(ctx, 60));
    });

    static RateLimitPartition<string> PerIp(HttpContext ctx, int alMinuto) =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = alMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });

    /// <summary>Legge il corpo fino a <paramref name="max"/> byte; null se più lungo (→ 413), senza mai tenerne in memoria di più.</summary>
    public static async Task<byte[]?> LeggiCorpo(HttpRequest req, CancellationToken ct, int max = MaxCorpoWebhook)
    {
        if (req.ContentLength > max) return null;
        using var ms = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int letti;
        while ((letti = await req.Body.ReadAsync(buffer, ct)) > 0)
        {
            if (ms.Length + letti > max) return null;
            ms.Write(buffer, 0, letti);
        }
        return ms.ToArray();
    }
}
