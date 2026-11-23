using System.Threading.RateLimiting;
using Inlinea.AssoAste.Code;
using Inlinea.AssoAste.Controllers;
using Inlinea.AssoAste.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Rewrite;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration));
builder.Services.AddControllersWithViews();

// Backend (contatto, richiesta, email): URL base in configurazione, token di servizio solo da user-secrets/variabili d'ambiente.
builder.Services.Configure<BackendOptions>(builder.Configuration.GetSection("Backend"));
builder.Services.AddHttpClient<IBackendSito, BackendSito>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddHttpClient<IAccountSito, AccountSito>(c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(SessioneSito.Configura);
builder.Services.AddAuthorization();
// Login, magic link, registrazione e recupero password: 5 richieste al minuto per IP (il Backend limita anche per email).
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AccountController.PoliticaLimite, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.Configure<RecaptchaOptions>(builder.Configuration.GetSection("Recaptcha"));
builder.Services.AddHttpClient<IRecaptcha, Recaptcha>(c => c.Timeout = TimeSpan.FromSeconds(10));

var app = builder.Build();

CacheHelper.Configura(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), app.Environment.IsDevelopment());

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error/500");
    app.UseHsts();
}
app.UseHttpsRedirection();
// Come la regola IIS del legacy "Redirect Page prefix": /Page/xxx -> /xxx (301), maiuscole indifferenti.
app.UseRewriter(new RewriteOptions().AddRedirect("(?i)^Page/(.+)$", "$1", StatusCodes.Status301MovedPermanently));
app.UseStatusCodePagesWithReExecute("/Error/{0}");

// Come la outboundRule IIS del legacy: cache pubblica di 30 giorni sugli statici (i link hanno ?v= da CacheHelper).
string[] estensioniCache = [".js", ".css", ".avif", ".webp", ".jpg", ".jpeg", ".png", ".svg", ".woff", ".woff2"];
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        if (estensioniCache.Contains(Path.GetExtension(ctx.File.Name), StringComparer.OrdinalIgnoreCase))
            ctx.Context.Response.Headers[HeaderNames.CacheControl] = "public, max-age=2592000";
    },
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program;
