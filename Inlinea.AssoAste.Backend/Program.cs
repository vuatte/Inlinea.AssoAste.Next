using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentValidation;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console());

builder.Services.AddOpenApi();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.Incidenti.IncidentStateService>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.Incidenti.AssegnazioneService>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.Acquisto.AcquistoService>();
// Radice allegati: relativa = sotto la cartella dell'app (solo sviluppo); in produzione un percorso assoluto con permessi al pool IIS.
builder.Services.AddSingleton<Inlinea.AssoAste.Backend.Storage.IAllegatoStorage>(sp =>
    new Inlinea.AssoAste.Backend.Storage.FileSystemAllegatoStorage(Path.Combine(
        sp.GetRequiredService<IHostEnvironment>().ContentRootPath, builder.Configuration["Allegati:Root"] ?? "App_Data/allegati")));
builder.Services.AddDbContext<AssoAsteDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("AssoAste")));

// La chiave NON sta nel repo: user-secrets in sviluppo, variabile d'ambiente / vault altrove.
var jwt = builder.Configuration.GetSection("Jwt");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
    jwt["SigningKey"] ?? throw new InvalidOperationException("Jwt:SigningKey mancante (usare user-secrets).")));

// JWT = schema predefinito per la SPA e i service token; Negotiate (AD) serve solo a /auth/token.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt["Issuer"],
        ValidAudience = jwt["Audience"],
        IssuerSigningKey = signingKey,
        ClockSkew = TimeSpan.FromMinutes(1)
    })
    .AddNegotiate();
builder.Services.AddPermessi();
builder.Services.AddScoped<GestioneAccessi>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.Impostazioni.ImpostazioniService>();
// Credenziali OpenCluster solo da user-secrets / variabili d'ambiente (sezione "OpenCluster": BaseUrl, User, Password).
builder.Services.Configure<Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster.OpenClusterOptions>(builder.Configuration.GetSection("OpenCluster"));
builder.Services.AddHttpClient<Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster.IOpenClusterClient,
    Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster.OpenClusterClient>(c => c.Timeout = TimeSpan.FromSeconds(15));
// WebAPI pubblica di astegiudiziarie (URL della scheda annuncio), come AstegiudiziarieWebAPI nel Web.config del sito.
builder.Services.AddHttpClient(Inlinea.AssoAste.Backend.Features.RicercheSalvate.SimulaEndpoint.ClientAstegiudiziarie, c =>
{
    c.BaseAddress = new Uri(builder.Configuration["Astegiudiziarie:WebApi"] ?? "https://sviluppowebapi.astegiudiziarie.it/api/");
    c.Timeout = TimeSpan.FromSeconds(10);
});
// Email: cartella pickup in sviluppo, SMTP in produzione (Email:Smtp:*); credenziali e Email:Test:A da user-secrets.
builder.Services.Configure<Inlinea.AssoAste.Backend.Features.Email.EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddSingleton(sp => Inlinea.AssoAste.Backend.Features.Email.EmailTrasporto.Crea(
    sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Inlinea.AssoAste.Backend.Features.Email.EmailOptions>>().Value.Smtp));
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.Email.EmailService>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.Email.GestioneModelliEmail>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.Contratto.ContrattoService>();
builder.Services.Configure<Inlinea.AssoAste.Backend.Features.Contratto.DocuSignOptions>(builder.Configuration.GetSection("DocuSign"));
builder.Services.AddSingleton<Inlinea.AssoAste.Backend.Features.Contratto.DocuSignTokenCache>();
builder.Services.AddHttpClient<Inlinea.AssoAste.Backend.Features.Contratto.IDocuSign, Inlinea.AssoAste.Backend.Features.Contratto.DocuSignClient>(c => c.Timeout = TimeSpan.FromSeconds(30));
builder.Services.Configure<Inlinea.AssoAste.Backend.Features.Pagamento.StripeOptions>(builder.Configuration.GetSection("Stripe"));
builder.Services.AddHttpClient<Inlinea.AssoAste.Backend.Features.Pagamento.IStripe, Inlinea.AssoAste.Backend.Features.Pagamento.StripeClient>(c => c.Timeout = TimeSpan.FromSeconds(30));
Inlinea.AssoAste.Backend.Security.EndpointAnonimi.AggiungiLimiti(builder.Services);
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.AccountSito.PasswordSito>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.AccountSito.TokenAccessoService>();
builder.Services.AddOptions<Inlinea.AssoAste.Backend.Features.AccountSito.AccountSitoOptions>().Bind(builder.Configuration.GetSection("Sito"))
    .Validate(o => Inlinea.AssoAste.Backend.Features.AccountSito.AccountSitoOptions.UrlValido(o.UrlBase), "Sito:UrlBase deve essere un URL https assoluto.").ValidateOnStart();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.AccountSito.AccountSitoService>();
builder.Services.AddScoped<Inlinea.AssoAste.Backend.Features.AccountSito.PraticheSitoService>();
builder.Services.AddSingleton<Inlinea.AssoAste.Backend.Features.AccountSito.CodaEmailAccesso>();
builder.Services.AddHostedService<Inlinea.AssoAste.Backend.Features.AccountSito.EmailAccessoWorker>();
// Chiavi di DataProtection (antiforgery e cookie), nel profilo utente / del pool IIS.
builder.Services.AddDataProtection();
// Gli enum dell'API staff (es. tipo di attivita') escono come stringhe; i DTO di compatibilita' col CRM usano int e non cambiano.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
// CORS solo in sviluppo (Vite su :5173); in produzione Client e backend stanno sullo stesso dominio.
if (builder.Environment.IsDevelopment())
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();
// Configurazione email mancante: meglio fermarsi all'avvio che al primo invio.
app.Services.GetRequiredService<Inlinea.AssoAste.Backend.Features.Email.IEmailTrasporto>();
Inlinea.AssoAste.Backend.Features.Contratto.ContrattoService.ImpostaLicenza(
    app.Configuration["Aspose:LicenzaWords"] is { Length: > 0 } lic ? Path.Combine(app.Environment.ContentRootPath, lic) : null, app.Logger);

if (string.IsNullOrWhiteSpace(app.Configuration["DocuSign:HmacKey"]))
    app.Logger.LogWarning("DocuSign:HmacKey mancante: webhook DocuSign: tutte le notifiche saranno rifiutate (401).");
if (string.IsNullOrWhiteSpace(app.Configuration["DocuSign:UrlWebhook"]))
    app.Logger.LogWarning("DocuSign:UrlWebhook mancante: le buste partiranno senza notifiche (webhook) verso questo Backend.");
if (string.IsNullOrWhiteSpace(app.Configuration["Stripe:SecretKey"]))
    app.Logger.LogWarning("Stripe:SecretKey mancante: i link di pagamento Stripe non potranno essere creati.");
if (string.IsNullOrWhiteSpace(app.Configuration["Stripe:WebhookSecret"]))
    app.Logger.LogWarning("Stripe:WebhookSecret mancante: webhook Stripe: tutte le notifiche saranno rifiutate.");
if (string.IsNullOrWhiteSpace(app.Configuration["Stripe:UrlPagamento"]))
    app.Logger.LogWarning("Stripe:UrlPagamento mancante: i link di pagamento Stripe non potranno essere composti.");
if (string.IsNullOrWhiteSpace(app.Configuration["DocuSign:UrlFirma"]))
    app.Logger.LogWarning("DocuSign:UrlFirma mancante: l'email di firma AssoAste rimanda all'area riservata invece che alla firma.");
// Come il default di Serilog, ma con il codice di /paga mascherato (i log restano 90 giorni).
app.UseSerilogRequestLogging(o => o.GetMessageTemplateProperties = (http, path, ms, stato) =>
[
    new("RequestMethod", new Serilog.Events.ScalarValue(http.Request.Method)),
    new("RequestPath", new Serilog.Events.ScalarValue(Inlinea.AssoAste.Backend.Features.Pagamento.PagamentoEndpoints.PathPerLog(path))),
    new("StatusCode", new Serilog.Events.ScalarValue(stato)),
    new("Elapsed", new Serilog.Events.ScalarValue(ms)),
]);
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseHttpsRedirection();
if (app.Environment.IsDevelopment()) app.UseCors();
// Limiti di frequenza per IP sugli endpoint anonimi (/paga, /firma e webhook), prima dell'autenticazione.
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuditImpersonazione();
app.UseAuthorization();

Inlinea.AssoAste.Backend.Features.Incidenti.IncidentEndpoints.MapIncidenti(app);
Inlinea.AssoAste.Backend.Features.Contatti.ContactEndpoints.MapContatti(app);
Inlinea.AssoAste.Backend.Features.Clienti.ClientiEndpoints.MapClienti(app);
Inlinea.AssoAste.Backend.Features.Richieste.RichiesteContract.MapRichieste(app);
Inlinea.AssoAste.Backend.Features.Richieste.AnnotazioniEndpoints.MapAnnotazioni(app);
Inlinea.AssoAste.Backend.Features.PreistruttoriaOfferenti.PreistruttoriaContract.MapPreistruttoria(app);
Inlinea.AssoAste.Backend.Features.Accessi.MeEndpoint.MapMe(app);
Inlinea.AssoAste.Backend.Features.Accessi.AccessiEndpoints.MapAccessi(app);
Inlinea.AssoAste.Backend.Features.RicercheSalvate.UtentiRicerche.MapUtentiRicerche(app);
Inlinea.AssoAste.Backend.Features.RicercheSalvate.SimulaEndpoint.MapSimula(app);
Inlinea.AssoAste.Backend.Features.Email.ModelliEmailEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.Prodotti.ProdottiEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.Notifiche.DestinatariStaffEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.Notifiche.NotificaStaffEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.Impostazioni.ImpostazioniEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.Acquisto.AcquistoEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.Contratto.ContrattoEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.Contratto.DocuSignWebhook.Map(app);
Inlinea.AssoAste.Backend.Features.Pagamento.PagamentoEndpoints.Map(app);
Inlinea.AssoAste.Backend.Features.AccountSito.AccountSitoEndpoints.Map(app);
app.MapGet("/health",() => Results.Ok(new { status = "ok" })).AllowAnonymous();

// Avviso se nessuno puo' amministrare gli accessi (ne' Admin in DB ne' Auth:BootstrapAdmins).
try
{
    using var scope = app.Services.CreateScope();
    var haAdmin = scope.ServiceProvider.GetRequiredService<AssoAsteDbContext>()
        .UtentiRuoli.Any(r => r.RuoloId == Inlinea.AssoAste.Backend.Features.Accessi.Ruolo.AdminId);
    if (!haAdmin && (app.Configuration.GetSection("Auth:BootstrapAdmins").Get<string[]>() ?? []).Length == 0)
        Log.Warning("Nessun utente Admin e Auth:BootstrapAdmins vuoto: nessuno potra' gestire gli accessi.");
}
catch (Exception ex) { Log.Warning(ex, "Controllo Admin all'avvio non riuscito (database o migrazioni non disponibili?)."); }

// Modelli email del catalogo mancanti nel DB: creati con il testo originale (mai sovrascritti).
try
{
    using var scope = app.Services.CreateScope();
    var creati = await Inlinea.AssoAste.Backend.Features.Email.SeedModelliEmail.Esegui(scope.ServiceProvider.GetRequiredService<AssoAsteDbContext>());
    if (creati > 0) Log.Information("Creati {Creati} modelli email con il testo originale.", creati);
}
catch (Exception ex) { Log.Warning(ex, "Seed dei modelli email non riuscito (migration ModelliEmail applicata?)."); }

// Login AD (Windows/Kerberos) -> JWT per la SPA. shortcut: nessun ruolo/claim nel JWT: ruoli e permessi vengono dal DB (vedi Features/Accessi).
app.MapPost("/auth/token", (ClaimsPrincipal user) =>
{
    var token = new JwtSecurityToken(
        jwt["Issuer"], jwt["Audience"],
        [new Claim(ClaimTypes.Name, user.Identity!.Name!)],
        expires: DateTime.UtcNow.AddHours(8),
        signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { access_token = new JwtSecurityTokenHandler().WriteToken(token) });
}).RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = NegotiateDefaults.AuthenticationScheme });

// "Visualizza come": token a nome di un altro utente (1 ora, claim impersonato_da), solo con accessi.impersona.
Inlinea.AssoAste.Backend.Features.Accessi.ImpersonaEndpoint.MapImpersona(app, jwt["Issuer"], jwt["Audience"], signingKey);

// Emissione service token per il sito pubblico. Solo gli utenti AD elencati in Auth:ServiceTokenAdmins (vuoto = disabilitato).
app.MapPost("/auth/service-token", (ServiceTokenRequest r, ClaimsPrincipal user, IConfiguration cfg) =>
{
    var admins = cfg.GetSection("Auth:ServiceTokenAdmins").Get<string[]>() ?? [];
    if (!admins.Contains(user.Identity!.Name, StringComparer.OrdinalIgnoreCase)) return Results.Forbid();
    if (string.IsNullOrWhiteSpace(r.Client) || r.Controllers.Length == 0 || r.Networks.Length == 0 || r.Giorni is < 1 or > 3650)
        return Results.BadRequest(new { message = "Servono client, controllers, networks e giorni (1-3650)." });
    var token = new JwtSecurityToken(
        jwt["Issuer"], jwt["Audience"],
        [new Claim("sub", r.Client), new Claim(ServiceTokenFilter.AllowedControllersClaim, string.Join(',', r.Controllers)),
         new Claim(ServiceTokenFilter.AllowedNetworksClaim, string.Join(',', r.Networks))],
        expires: DateTime.UtcNow.AddDays(r.Giorni),
        signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { access_token = new JwtSecurityTokenHandler().WriteToken(token) });
}).RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = NegotiateDefaults.AuthenticationScheme });

app.Run();

record ServiceTokenRequest(string Client, string[] Controllers, string[] Networks, int Giorni);
