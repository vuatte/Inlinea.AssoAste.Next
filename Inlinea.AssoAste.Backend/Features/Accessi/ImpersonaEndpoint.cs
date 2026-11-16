using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Accessi;

public record ImpersonaRequest(string? Account);

/// <summary>Logica di "Visualizza come": un Admin ottiene un token a nome di un altro utente registrato (azioni di scrittura incluse, per scelta).</summary>
public static class Impersonazione
{
    public const string ClaimImpersonatoDa = "impersonato_da";
    public static readonly TimeSpan Durata = TimeSpan.FromHours(1);

    public static bool InCorso(ClaimsPrincipal user) => user.HasClaim(c => c.Type == ClaimImpersonatoDa);

    /// <summary>Con un token di impersonificazione ricontrolla l'ATTORE (attivo e ancora con accessi.impersona), cosi' un Admin declassato non conserva l'accesso fino alla scadenza del token. Token normale: sempre true.</summary>
    public static async Task<bool> AttoreValidoAsync(ClaimsPrincipal user, IAccessoService accessi, CancellationToken ct)
    {
        var attore = user.FindFirst(ClaimImpersonatoDa)?.Value;
        if (attore is null) return true;
        var a = await accessi.RisolviAsync(attore, ct);
        return a is not null && a.Permessi.Contains(Permessi.AccessiImpersona);
    }

    /// <summary>Nome per i log: il target, con l'attore reale se in impersonificazione.</summary>
    public static string? NomeAttore(this ClaimsPrincipal user) =>
        user.FindFirst(ClaimImpersonatoDa)?.Value is { } da ? $"{user.Identity?.Name} (impersonato da {da})" : user.Identity?.Name;

    /// <summary>Solo valori numerici o guid (mai testo libero) finiscono nel log.</summary>
    public static string? IncidentIdValido(string? v) => long.TryParse(v, out var n) ? n.ToString() : Guid.TryParse(v, out var g) ? g.ToString() : null;

    /// <summary>Verifica le regole e restituisce l'account del target come memorizzato; non crea mai utenti.</summary>
    public static async Task<(Esito Esito, string? Account)> ValutaAsync(ClaimsPrincipal chi, string? account, AssoAsteDbContext db, IAccessoService accessi, CancellationToken ct)
    {
        if (InCorso(chi)) return (Esito.Errore(EsitoCodice.Conflitto, "Stai gia' visualizzando come un altro utente: torna al tuo utente prima."), null);
        var norm = account?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(norm)) return (Esito.Errore(EsitoCodice.NonValido, "Account obbligatorio."), null);
        if (norm == chi.Identity?.Name?.Trim().ToUpperInvariant()) return (Esito.Errore(EsitoCodice.NonValido, "Non puoi visualizzare come te stesso."), null);
        var u = await db.UtentiApp.AsNoTracking().FirstOrDefaultAsync(x => x.Account.ToUpper() == norm, ct);
        if (u is null) return (Esito.Errore(EsitoCodice.NonTrovato, "Utente non trovato."), null);
        if (!u.Attivo) return (Esito.Errore(EsitoCodice.NonValido, "L'utente e' disattivato."), null);
        // accessi.impersona in un ruolo personalizzato equivarrebbe a Admin: il target non deve avere permessi che l'attore non ha.
        var chiA = await accessi.RisolviAsync(chi.Identity!.Name!, ct);
        var targetA = await accessi.RisolviAsync(u.Account, ct);
        if (chiA is null || targetA is null || !targetA.Permessi.IsSubsetOf(chiA.Permessi))
            return (Esito.Errore(EsitoCodice.NonValido, "Non puoi visualizzare come un utente con permessi che tu non hai."), null);
        return (Esito.Fatto(u.Id), u.Account);
    }

    /// <summary>Stesso emittente/audience/chiave del login Negotiate; /auth/token non cambia.</summary>
    public static string CreaToken(string? issuer, string? audience, SecurityKey key, string accountTarget, string accountReale) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer, audience,
            [new Claim(ClaimTypes.Name, accountTarget), new Claim(ClaimImpersonatoDa, accountReale)],
            expires: DateTime.UtcNow.Add(Durata),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));

    // Audit: solo le richieste che modificano stato; il percorso e' senza query string (nessun dato personale).
    public static bool DaRegistrare(ClaimsPrincipal user, string metodo) =>
        InCorso(user) && !HttpMethods.IsGet(metodo) && !HttpMethods.IsHead(metodo) && !HttpMethods.IsOptions(metodo);

    /// <summary>Middleware da mettere dopo UseAuthentication. Logga dopo la richiesta (anche se fallisce) con lo status; solo percorso e incidentId valido, mai body o altri parametri.</summary>
    public static IApplicationBuilder UseAuditImpersonazione(this IApplicationBuilder app) => app.Use(async (ctx, next) =>
    {
        if (!DaRegistrare(ctx.User, ctx.Request.Method)) { await next(); return; }
        var stato = 500; // se la richiesta lancia, resta 500
        try { await next(); stato = ctx.Response.StatusCode; }
        finally
        {
            Log.Information("Azione in impersonificazione: {Attore} come {Utente} {Metodo} {Percorso} -> {Stato} incidentId={IncidentId}",
                ctx.User.FindFirst(ClaimImpersonatoDa)?.Value, ctx.User.Identity?.Name, ctx.Request.Method, ctx.Request.Path.Value, stato,
                IncidentIdValido(ctx.Request.Query["incidentId"].FirstOrDefault()));
        }
    });
}

public static class ImpersonaEndpoint
{
    // Schema JWT predefinito (non Negotiate): serve il token della SPA. Il token impersonato porta i permessi del target (li risolve il PermessoHandler da Name).
    public static void MapImpersona(this IEndpointRouteBuilder app, string? issuer, string? audience, SecurityKey key) =>
        app.MapPost("/auth/impersona", async (ImpersonaRequest r, HttpContext http, AssoAsteDbContext db, IAccessoService accessi) =>
        {
            var (e, target) = await Impersonazione.ValutaAsync(http.User, r.Account, db, accessi, http.RequestAborted);
            if (!e.Ok)
                return e.Codice switch
                {
                    EsitoCodice.NonTrovato => Results.NotFound(new { message = e.Messaggio }),
                    EsitoCodice.NonValido => Results.BadRequest(new { message = e.Messaggio }),
                    _ => Results.Json(new { message = e.Messaggio }, statusCode: StatusCodes.Status409Conflict),
                };
            var attore = http.User.Identity!.Name!;
            Log.Information("Impersonificazione avviata: {Attore} come {Utente}", attore, target);
            return Results.Ok(new { access_token = Impersonazione.CreaToken(issuer, audience, key, target!, attore) });
        }).RequireAuthorization(Permessi.AccessiImpersona);
}
