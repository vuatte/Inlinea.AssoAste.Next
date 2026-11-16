using System.Security.Claims;

namespace Inlinea.AssoAste.Backend.Features.Accessi;

public static class MeEndpoint
{
    // impersonatoDa: account reale dell'Admin quando il token e' di "Visualizza come", altrimenti null.
    public static (string account, string? nome, IEnumerable<string> ruoli, IEnumerable<string> permessi, string? impersonatoDa) Mappa(Accesso a, ClaimsPrincipal user) =>
        (a.Account, a.Nome, a.Ruoli.Order(), a.Permessi.Order(), user.FindFirst(Impersonazione.ClaimImpersonatoDa)?.Value);

    /// <summary>Profilo dell'utente del token; null (-> 403) se disattivato o, in impersonificazione, se l'attore non e' piu' valido (cosi' il Client esce dallo stato).</summary>
    public static async Task<Accesso?> ProfiloAsync(ClaimsPrincipal user, IAccessoService accessi, CancellationToken ct)
    {
        var nome = user.Identity?.Name;
        if (string.IsNullOrEmpty(nome)) return null;
        var a = await accessi.RisolviAsync(nome, ct);
        return a is not null && await Impersonazione.AttoreValidoAsync(user, accessi, ct) ? a : null;
    }

    public static void MapMe(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/me", async (HttpContext http, IAccessoService accessi, CancellationToken ct) =>
        {
            var a = await ProfiloAsync(http.User, accessi, ct);
            if (a is null) return Results.StatusCode(StatusCodes.Status403Forbidden);
            var m = Mappa(a, http.User);
            return Results.Ok(new { m.account, m.nome, m.ruoli, m.permessi, m.impersonatoDa });
        }).RequireAuthorization();
}
