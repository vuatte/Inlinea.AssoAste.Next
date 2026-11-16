using System.Net;
using System.Security.Claims;
using Inlinea.AssoAste.Backend.Security;

namespace Inlinea.AssoAste.Backend.Tests;

public class ServiceTokenFilterTests
{
    static ClaimsPrincipal Utente(string? controllers = null, string? networks = null)
    {
        var claims = new List<Claim> { new("sub", "sito") };
        if (controllers is not null) claims.Add(new(ServiceTokenFilter.AllowedControllersClaim, controllers));
        if (networks is not null) claims.Add(new(ServiceTokenFilter.AllowedNetworksClaim, networks));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    static readonly IPAddress Ip = IPAddress.Parse("192.168.110.25");

    [Fact] public void TokenSenzaClaim_NessunaRestrizione() => Assert.Null(ServiceTokenFilter.Valuta(Utente(), "incidenti", Ip));

    [Fact] public void ControllerAmmesso_Ok() => Assert.Null(ServiceTokenFilter.Valuta(Utente("Contact,Incident", "192.168.110.0/24"), "contact", Ip));

    [Fact] public void ControllerNonAmmesso_Rifiutato() => Assert.NotNull(ServiceTokenFilter.Valuta(Utente("contact"), "incidenti", Ip));

    [Fact] public void ReteNonAmmessa_Rifiutata() => Assert.NotNull(ServiceTokenFilter.Valuta(Utente("contact", "10.0.0.0/8"), "contact", Ip));

    [Fact] public void IpSingolo_EMappatoIPv6_Ammessi() =>
        Assert.Null(ServiceTokenFilter.Valuta(Utente("contact", "192.168.110.25"), "contact", Ip.MapToIPv6()));

    [Fact] public void IpSconosciuto_Rifiutato() => Assert.NotNull(ServiceTokenFilter.Valuta(Utente(networks: "192.168.110.0/24"), "contact", null));
}
