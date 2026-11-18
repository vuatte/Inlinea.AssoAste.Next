using System.Security.Claims;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Inlinea.AssoAste.Backend.Tests.Email;

/// <summary>POST /api/email/invia: solo i token di servizio, non i JWT dello staff (altrimenti è un relay con il marchio).</summary>
public class InviaEmailAutorizzazioneTests
{
    static IAuthorizationService Servizio()
    {
        var s = new ServiceCollection().AddLogging();
        s.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        s.AddDbContext<Inlinea.AssoAste.Backend.Data.AssoAsteDbContext>(o => Microsoft.EntityFrameworkCore.InMemoryDbContextOptionsExtensions.UseInMemoryDatabase(o, Guid.NewGuid().ToString()));
        s.AddPermessi();
        return s.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    static ClaimsPrincipal Utente(params Claim[] claims) => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "DOM\\u"), .. claims], "test"));

    [Fact]
    public async Task UtenteStaff_Rifiutato() =>
        Assert.False((await Servizio().AuthorizeAsync(Utente(), ServiceTokenFilter.PolicySoloServizio)).Succeeded);

    [Fact]
    public async Task TokenDiServizio_Ammesso() =>
        Assert.True((await Servizio().AuthorizeAsync(Utente(new Claim(ServiceTokenFilter.AllowedControllersClaim, "email")), ServiceTokenFilter.PolicySoloServizio)).Succeeded);
}
