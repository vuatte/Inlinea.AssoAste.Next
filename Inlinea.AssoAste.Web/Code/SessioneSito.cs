using System.Globalization;
using System.Security.Claims;
using Inlinea.AssoAste.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Inlinea.AssoAste.Code;

/// <summary>Sessione dell'utente del sito: cookie di autenticazione, riconvalidato sul Backend ogni 10 minuti.</summary>
public static class SessioneSito
{
    public const string ClaimId = "idAnagrafica", ClaimStamp = "stamp";
    const string Verificato = "verificatoIl";
    static readonly TimeSpan IntervalloRiconvalida = TimeSpan.FromMinutes(10);

    public static ClaimsPrincipal Principal(UtenteSito u) => new(new ClaimsIdentity(
    [
        new Claim(ClaimId, u.Id.ToString(CultureInfo.InvariantCulture)),
        new Claim(ClaimStamp, u.Stamp.ToString()),
        new Claim(ClaimTypes.Name, $"{u.Nome} {u.Cognome}".Trim()),
        new Claim(ClaimTypes.Email, u.Email),
    ], CookieAuthenticationDefaults.AuthenticationScheme));

    public static Task Accedi(HttpContext http, UtenteSito u) =>
        http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, Principal(u),
            new AuthenticationProperties { Items = { [Verificato] = Adesso(http).ToString("O", CultureInfo.InvariantCulture) } });

    public static void Configura(CookieAuthenticationOptions o)
    {
        o.LoginPath = "/Account/Login";
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.Events.OnValidatePrincipal = Riconvalida;
    }

    static DateTimeOffset Adesso(HttpContext http) => http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();

    static async Task Riconvalida(CookieValidatePrincipalContext ctx)
    {
        var adesso = Adesso(ctx.HttpContext);
        if (ctx.Properties.Items.TryGetValue(Verificato, out var s) && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, out var ultimo)
            && adesso - ultimo < IntervalloRiconvalida) return;

        if (!int.TryParse(ctx.Principal?.FindFirstValue(ClaimId), CultureInfo.InvariantCulture, out var id))
        {
            await Rifiuta(ctx);
            return;
        }
        ProfiloSito? profilo;
        try { profilo = await ctx.HttpContext.RequestServices.GetRequiredService<IAccountSito>().Profilo(id, ctx.HttpContext.RequestAborted); }
        catch (BackendSitoException)
        {
            // Backend giù: sessione mantenuta; si ritenta tra circa un minuto, non a ogni richiesta (timeout 15s)
            ctx.Properties.Items[Verificato] = (adesso - IntervalloRiconvalida + TimeSpan.FromMinutes(1)).ToString("O", CultureInfo.InvariantCulture);
            ctx.ShouldRenew = true;
            return;
        }
        if (profilo is not { Attivo: true } || profilo.Stamp.ToString() != ctx.Principal!.FindFirstValue(ClaimStamp))
        {
            await Rifiuta(ctx);
            return;
        }
        ctx.Properties.Items[Verificato] = adesso.ToString("O", CultureInfo.InvariantCulture);
        ctx.ShouldRenew = true;
    }

    static async Task Rifiuta(CookieValidatePrincipalContext ctx)
    {
        ctx.RejectPrincipal();
        await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
