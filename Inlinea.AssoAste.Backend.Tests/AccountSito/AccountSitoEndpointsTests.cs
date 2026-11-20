using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Inlinea.AssoAste.Backend.Tests.AccountSito;

public class AccountSitoEndpointsTests
{
    static IAuthorizationService Autorizzazione()
    {
        var s = new ServiceCollection().AddLogging();
        s.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        s.AddDbContext<AssoAsteDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        s.AddPermessi();
        return s.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    static ClaimsPrincipal Utente(params Claim[] claims) => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "DOM_u"), .. claims], "test"));

    [Fact]
    public async Task TokenStaff_Rifiutato() =>
        Assert.False((await Autorizzazione().AuthorizeAsync(Utente(), ServiceTokenFilter.PolicySoloServizio)).Succeeded);

    [Fact]
    public void TokenServizioSenzaRisorsaAccount_Rifiutato()
    {
        var u = Utente(new Claim(ServiceTokenFilter.AllowedControllersClaim, "contact,incident,email"));
        Assert.NotNull(ServiceTokenFilter.Valuta(u, AccountSitoEndpoints.Risorsa, null));
        Assert.Null(ServiceTokenFilter.Valuta(Utente(new Claim(ServiceTokenFilter.AllowedControllersClaim, "email,account")), AccountSitoEndpoints.Risorsa, null));
    }

    // Servizio vero su InMemory; la coda non viene svuotata (nessun invio nei test).
    static (AccountSitoService, AssoAsteDbContext, PasswordSito) Servizio()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var clock = TimeProvider.System;
        var pwd = new PasswordSito(db, clock);
        return (new AccountSitoService(db, pwd, new TokenAccessoService(db, clock), new CodaEmailAccesso(), clock), db, pwd);
    }

    [Fact]
    public async Task Login_401_MessaggioGenerico_UgualePerUtenteInesistenteEPasswordErrata()
    {
        var (s, db, pwd) = Servizio();
        var u = new AnagraficaLegacy { Username = "mario@example.com", Email = "mario@example.com", Cognome = "Rossi", Attivo = true, GlobalId = Guid.NewGuid() };
        db.AnagraficheLegacy.Add(u);
        await db.SaveChangesAsync();
        await pwd.Imposta(u, "Password2024!", default);

        var a = Assert.IsType<JsonHttpResult<MessaggioErrore>>(await AccountSitoEndpoints.Login(new LoginRichiesta("nessuno@example.com", "Password2024!"), s, default));
        var b = Assert.IsType<JsonHttpResult<MessaggioErrore>>(await AccountSitoEndpoints.Login(new LoginRichiesta("mario@example.com", "Sbagliata2024!"), s, default));
        Assert.Equal(401, a.StatusCode);
        Assert.Equal(401, b.StatusCode);
        Assert.Equal("Email o password non corretti.", a.Value!.Message);
        Assert.Equal(a.Value.Message, b.Value!.Message);
    }

    [Fact]
    public async Task MagicLink_202_ancheEmailInesistente() =>
        Assert.IsType<Accepted>(await AccountSitoEndpoints.MagicLink(new EmailRichiesta("nessuno@example.com"), Servizio().Item1, default));

    [Theory]
    [InlineData("MagicLink")]
    [InlineData("reset")]
    [InlineData("Boh")]
    [InlineData("7")]
    [InlineData("MagicLink,Attivazione")]
    public async Task TokenConsuma_400_LinkNonValido(string scopo)
    {
        var r = await AccountSitoEndpoints.Consuma(new ConsumaRichiesta("token-inventato", scopo, "Password2024!"), Servizio().Item1, default);
        var j = Assert.IsType<JsonHttpResult<MessaggioErrore>>(r);
        Assert.Equal(400, j.StatusCode);
        Assert.Equal("Il link non è valido o è scaduto.", j.Value!.Message);
    }

    static EndpointFilterInvocationContext Ctx() => EndpointFilterInvocationContext.Create(new DefaultHttpContext());

    [Fact]
    public async Task Filtro_AccountNonValido_400ConMessaggio()
    {
        var r = await AccountSitoEndpoints.MappaErroriAccount(Ctx(), _ => throw new AccountNonValidoException("Dato errato."));
        var j = Assert.IsType<JsonHttpResult<MessaggioErrore>>(r);
        Assert.Equal(400, j.StatusCode);
        Assert.Equal("Dato errato.", j.Value!.Message);
    }

    [Fact]
    public async Task Filtro_SenzaErrori_PassaInvariato()
    {
        var atteso = new object();
        Assert.Same(atteso, await AccountSitoEndpoints.MappaErroriAccount(Ctx(), _ => ValueTask.FromResult<object?>(atteso)));
    }

    [Fact]
    public async Task CampiMancanti_400ConMessaggio_MaiEccezione()
    {
        var s = Servizio().Item1;
        var reg = new DatiRegistrazione("A", "B", "a@example.com", null, null, "Password2024!", null!);
        var prof = new DatiProfilo("A", "B", null, null, null!);
        foreach (var r in new[]
        {
            await AccountSitoEndpoints.Registrazione(reg, s, default),
            await AccountSitoEndpoints.Registrazione(reg with { Consensi = new Dictionary<int, bool>(), Password = null! }, s, default),
            await AccountSitoEndpoints.Aggiorna(1, prof, s, default),
            await AccountSitoEndpoints.CambiaPassword(1, new CambioPasswordRichiesta(null!, null!), s, default),
            await AccountSitoEndpoints.Login(new LoginRichiesta(null!, null!), s, default),
        })
            Assert.Equal(400, Assert.IsType<JsonHttpResult<MessaggioErrore>>(r).StatusCode);
    }
}
