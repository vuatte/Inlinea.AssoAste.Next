using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Inlinea.AssoAste.Backend.Tests;

public class ImpersonaTests
{
    static AssoAsteDbContext Db(params (string account, bool attivo)[] utenti)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        foreach (var (a, att) in utenti) db.UtentiApp.Add(new UtenteApp { Account = a, Attivo = att });
        db.SaveChanges();
        return db;
    }

    static ClaimsPrincipal Utente(string nome, string? impersonatoDa = null)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, nome) };
        if (impersonatoDa is not null) claims.Add(new Claim(Impersonazione.ClaimImpersonatoDa, impersonatoDa));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
    }

    static SymmetricSecurityKey Chiave() => new(new byte[32].Select((_, i) => (byte)(i + 1)).ToArray());

    static Accesso Acc(string account, IEnumerable<string> permessi) => new(Guid.NewGuid(), account, null, new HashSet<string>(), permessi.ToHashSet());

    // Servizio finto: l'admin ha tutti i permessi, gli altri quelli del ruolo User.
    static IAccessoService Servizio(Func<string, Accesso?>? f = null) => new Mappa(f ?? (a => Acc(a, a.Equals(@"DOM\admin", StringComparison.OrdinalIgnoreCase) ? Permessi.Tutti : Permessi.PerUtente)));

    class Mappa(Func<string, Accesso?> f) : IAccessoService
    {
        public Task<Accesso?> RisolviAsync(string account, CancellationToken ct) => Task.FromResult(f(account.Trim()));
    }

    static Task<(Esito Esito, string? Account)> Valuta(AssoAsteDbContext db, ClaimsPrincipal chi, string? target, IAccessoService? s = null) =>
        Impersonazione.ValutaAsync(chi, target, db, s ?? Servizio(), default);

    [Fact]
    public async Task TargetValido_Ok_RestituisceAccountComeMemorizzato()
    {
        var (e, acc) = await Valuta(Db((@"DOM\Mario", true)), Utente(@"DOM\admin"), @"DOM\Mario");
        Assert.True(e.Ok);
        Assert.Equal(@"DOM\Mario", acc);
    }

    [Fact]
    public async Task MaiuscoleEdSpazi_Ignorati()
    {
        var (e, acc) = await Valuta(Db((@"DOM\Mario", true)), Utente(@"DOM\admin"), @"  dom\MARIO ");
        Assert.True(e.Ok);
        Assert.Equal(@"DOM\Mario", acc);
    }

    [Fact]
    public async Task TargetSconosciuto_NonTrovato_NonCreaUtenti()
    {
        var db = Db((@"DOM\Mario", true));
        var (e, _) = await Valuta(db, Utente(@"DOM\admin"), @"DOM\nessuno");
        Assert.Equal(EsitoCodice.NonTrovato, e.Codice);
        Assert.Equal(1, db.UtentiApp.Count());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task AccountVuoto_NonValido(string? t) =>
        Assert.Equal(EsitoCodice.NonValido, (await Valuta(Db(), Utente(@"DOM\admin"), t)).Esito.Codice);

    [Fact]
    public async Task TargetDisattivato_NonValido()
    {
        var (e, _) = await Valuta(Db((@"DOM\Mario", false)), Utente(@"DOM\admin"), @"DOM\Mario");
        Assert.Equal(EsitoCodice.NonValido, e.Codice);
    }

    [Fact]
    public async Task SeStessi_NonValido()
    {
        var (e, _) = await Valuta(Db((@"DOM\admin", true)), Utente(@"DOM\admin"), @"dom\ADMIN");
        Assert.Equal(EsitoCodice.NonValido, e.Codice);
    }

    [Fact]
    public async Task GiaInImpersonificazione_Conflitto()
    {
        var (e, _) = await Valuta(Db((@"DOM\Mario", true), (@"DOM\Luca", true)), Utente(@"DOM\Mario", @"DOM\admin"), @"DOM\Luca");
        Assert.Equal(EsitoCodice.Conflitto, e.Codice);
    }

    // F3: il target non puo' avere permessi che l'attore non ha.
    [Fact]
    public async Task AttoreConSoloImpersona_VersoAdmin_Rifiutato()
    {
        var s = Servizio(a => a == @"DOM\boss" ? Acc(a, Permessi.Tutti) : Acc(a, [Permessi.AccessiImpersona]));
        var (e, _) = await Valuta(Db((@"DOM\boss", true)), Utente(@"DOM\x"), @"DOM\boss", s);
        Assert.Equal(EsitoCodice.NonValido, e.Codice);
    }

    [Fact]
    public async Task AdminVersoQualsiasiUtente_Ok() =>
        Assert.True((await Valuta(Db((@"DOM\Mario", true)), Utente(@"DOM\admin"), @"DOM\Mario")).Esito.Ok);

    [Fact]
    public async Task PermessiUguali_Ok()
    {
        var s = Servizio(a => Acc(a, Permessi.PerUtente));
        Assert.True((await Valuta(Db((@"DOM\Mario", true)), Utente(@"DOM\x"), @"DOM\Mario", s)).Esito.Ok);
    }

    // F1: l'attore viene ricontrollato a ogni richiesta (cache <= 60 s).
    static async Task<bool> Autorizza(ClaimsPrincipal u, IAccessoService s, string permesso)
    {
        var req = new PermessoRequirement(permesso);
        var ctx = new AuthorizationHandlerContext([req], u, null);
        await new PermessoHandler(s).HandleAsync(ctx);
        return ctx.HasSucceeded;
    }

    static IAccessoService Attore(Accesso? attore) =>
        Servizio(a => a == @"DOM\admin" ? attore : Acc(a, Permessi.Tutti));

    [Fact]
    public async Task Handler_AttoreDisattivato_Nega() =>
        Assert.False(await Autorizza(Utente(@"DOM\Mario", @"DOM\admin"), Attore(null), Permessi.RicercheVisualizza));

    [Fact]
    public async Task Handler_AttoreSenzaPiuPermesso_Nega() =>
        Assert.False(await Autorizza(Utente(@"DOM\Mario", @"DOM\admin"), Attore(Acc(@"DOM\admin", Permessi.PerUtente)), Permessi.RicercheVisualizza));

    [Fact]
    public async Task Handler_AttoreValido_Autorizza() =>
        Assert.True(await Autorizza(Utente(@"DOM\Mario", @"DOM\admin"), Attore(Acc(@"DOM\admin", Permessi.Tutti)), Permessi.RicercheVisualizza));

    [Fact]
    public async Task Handler_TokenNormale_Invariato() =>
        Assert.True(await Autorizza(Utente(@"DOM\Mario"), Attore(null), Permessi.RicercheVisualizza));

    [Fact]
    public async Task Me_AttoreNonPiuValido_Null_TokenNormaleOk()
    {
        Assert.Null(await MeEndpoint.ProfiloAsync(Utente(@"DOM\Mario", @"DOM\admin"), Attore(null), default));
        Assert.NotNull(await MeEndpoint.ProfiloAsync(Utente(@"DOM\Mario", @"DOM\admin"), Attore(Acc(@"DOM\admin", Permessi.Tutti)), default));
        Assert.NotNull(await MeEndpoint.ProfiloAsync(Utente(@"DOM\Mario"), Attore(null), default));
    }

    // F7
    [Fact]
    public void NomeAttore_IncludeImpersonatoDa()
    {
        Assert.Equal(@"DOM\Mario", Utente(@"DOM\Mario").NomeAttore());
        Assert.Equal(@"DOM\Mario (impersonato da DOM\admin)", Utente(@"DOM\Mario", @"DOM\admin").NomeAttore());
    }

    // F8
    [Theory]
    [InlineData("42", "42")]
    [InlineData("3f2504e0-4f89-11d3-9a0c-0305e82c3301", "3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [InlineData("abc'; drop", null)]
    [InlineData(null, null)]
    public void IncidentId_SoloNumericoOGuid(string? v, string? atteso) => Assert.Equal(atteso, Impersonazione.IncidentIdValido(v));

    [Fact]
    public void Token_HaNameTargetImpersonatoDaEScadenzaUnOra()
    {
        var jwt = Impersonazione.CreaToken("iss", "aud", Chiave(), @"DOM\Mario", @"DOM\admin");
        var t = new JwtSecurityTokenHandler().ReadJwtToken(jwt);
        Assert.Equal(@"DOM\Mario", t.Claims.Single(c => c.Type == ClaimTypes.Name).Value);
        Assert.Equal(@"DOM\admin", t.Claims.Single(c => c.Type == Impersonazione.ClaimImpersonatoDa).Value);
        Assert.Equal("iss", t.Issuer);
        Assert.Contains("aud", t.Audiences);
        Assert.InRange(t.ValidTo, DateTime.UtcNow.AddMinutes(50), DateTime.UtcNow.AddMinutes(61));
    }

    [Fact]
    public void Token_ValidabileConStessaChiave_EImpersonatoDaSopravvive()
    {
        var jwt = Impersonazione.CreaToken("iss", "aud", Chiave(), @"DOM\Mario", @"DOM\admin");
        var h = new JwtSecurityTokenHandler();
        var p = h.ValidateToken(jwt, new TokenValidationParameters { ValidIssuer = "iss", ValidAudience = "aud", IssuerSigningKey = Chiave() }, out _);
        Assert.Equal(@"DOM\admin", p.FindFirst(Impersonazione.ClaimImpersonatoDa)?.Value);
        Assert.Equal(@"DOM\Mario", p.Identity!.Name);
    }

    [Fact]
    public void Endpoint_RichiedeAccessiImpersona()
    {
        var b = WebApplication.CreateBuilder();
        b.Services.AddDbContext<AssoAsteDbContext>(o => o.UseInMemoryDatabase("meta"));
        b.Services.AddScoped<IAccessoService>(_ => Servizio()); // perche' l'inferenza lo riconosca come servizio
        var app = b.Build();
        ImpersonaEndpoint.MapImpersona(app, "iss", "aud", Chiave());
        var ep = ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == "/auth/impersona");
        Assert.Equal([Permessi.AccessiImpersona], ep.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).ToList());
    }

    class Finto(Accesso? a) : IAccessoService
    {
        public Task<Accesso?> RisolviAsync(string account, CancellationToken ct) => Task.FromResult(a);
    }

    [Fact]
    public async Task ChiamanteSenzaPermesso_NonAutorizzato()
    {
        var req = new PermessoRequirement(Permessi.AccessiImpersona);
        var ctx = new AuthorizationHandlerContext([req], Utente(@"DOM\x"), null);
        var a = new Accesso(Guid.NewGuid(), "x", null, new HashSet<string>(), Permessi.PerUtente.ToHashSet());
        await new PermessoHandler(new Finto(a)).HandleAsync(ctx);
        Assert.False(ctx.HasSucceeded);
    }

    [Fact]
    public void Me_ImpersonatoDa_NullPerTokenNormale_ValorePerImpersonificazione()
    {
        var a = new Accesso(Guid.NewGuid(), @"DOM\Mario", "Mario", new HashSet<string>(), new HashSet<string>());
        Assert.Null(MeEndpoint.Mappa(a, Utente(@"DOM\Mario")).impersonatoDa);
        Assert.Equal(@"DOM\admin", MeEndpoint.Mappa(a, Utente(@"DOM\Mario", @"DOM\admin")).impersonatoDa);
    }

    [Theory]
    [InlineData("POST", true)]
    [InlineData("PUT", true)]
    [InlineData("DELETE", true)]
    [InlineData("PATCH", true)]
    [InlineData("GET", false)]
    [InlineData("HEAD", false)]
    [InlineData("OPTIONS", false)]
    public void Audit_SoloMetodiCheModificano(string metodo, bool atteso) =>
        Assert.Equal(atteso, Impersonazione.DaRegistrare(Utente(@"DOM\Mario", @"DOM\admin"), metodo));

    [Fact]
    public void Audit_SenzaImpersonificazione_NonRegistra() =>
        Assert.False(Impersonazione.DaRegistrare(Utente(@"DOM\Mario"), "POST"));
}
