using System.Net;
using System.Security.Claims;

namespace Inlinea.AssoAste.Backend.Security;

/// <summary>Nome della risorsa a cui un gruppo di endpoint appartiene (equivale al "controller" del vecchio WebAPI).</summary>
public record ServiceResource(string Name);

/// <summary>
/// Applica i claim dei service token, come il vecchio ServiceTokenRestrictionFilter:
/// <c>allowedControllers</c> (risorse ammesse) e <c>allowedNetworks</c> (IP/CIDR di provenienza).
/// I token senza questi claim (es. quelli dello staff) non hanno restrizioni.
/// </summary>
public class ServiceTokenFilter(ILogger<ServiceTokenFilter> log) : IEndpointFilter
{
    public const string AllowedControllersClaim = "allowedControllers";
    /// <summary>Policy per gli endpoint riservati ai token di servizio (es. invio email del sito): i JWT dello staff non hanno il claim.</summary>
    public const string PolicySoloServizio = "token-servizio";
    public const string AllowedNetworksClaim = "allowedNetworks";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var http = ctx.HttpContext;
        var risorsa = http.GetEndpoint()?.Metadata.GetMetadata<ServiceResource>()?.Name ?? "";
        var errore = Valuta(http.User, risorsa, http.Connection.RemoteIpAddress);
        if (errore is null) return await next(ctx);
        // Si usa l'IP della connessione, non X-Forwarded-For (falsificabile dal chiamante).
        log.LogWarning("Service token rifiutato. Client: {Client}, Risorsa: {Risorsa}, IP: {Ip}, Motivo: {Motivo}",
            http.User.FindFirstValue("sub") ?? http.User.Identity?.Name, risorsa, http.Connection.RemoteIpAddress, errore);
        return Results.Json(new { message = errore }, statusCode: StatusCodes.Status403Forbidden);
    }

    /// <returns>null se la richiesta e' ammessa, altrimenti il motivo del rifiuto.</returns>
    public static string? Valuta(ClaimsPrincipal user, string risorsa, IPAddress? ip)
    {
        var controllers = user.FindFirstValue(AllowedControllersClaim);
        var networks = user.FindFirstValue(AllowedNetworksClaim);
        if (controllers is null && networks is null) return null;

        if (controllers is not null && !Split(controllers).Contains(risorsa, StringComparer.OrdinalIgnoreCase))
            return "Token non abilitato per questa risorsa.";
        if (networks is not null && !Split(networks).Any(n => InRete(n, ip)))
            return "Indirizzo di provenienza non abilitato per questo token.";
        return null;
    }

    static string[] Split(string v) => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Accetta un IP singolo o una rete CIDR (es. 192.168.110.0/24).</summary>
    static bool InRete(string rete, IPAddress? ip)
    {
        if (ip is null) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (rete.Contains('/')) return IPNetwork.TryParse(rete, out var net) && net.Contains(ip);
        return IPAddress.TryParse(rete, out var single) && single.Equals(ip);
    }
}
