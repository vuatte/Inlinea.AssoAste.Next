using Inlinea.AssoAste.Import;

namespace Inlinea.AssoAste.Backend.Tests.Import;

public class OpzioniTests
{
    [Fact]
    public void SenzaCrm_Errore()
    {
        Assert.Null(Opzioni.Leggi([], out var errore));
        Assert.Contains("--crm", errore);
    }

    [Fact]
    public void CrmNonHttps_Errore() => Assert.Null(Opzioni.Leggi(["--crm", "http://x"], out _));

    [Fact]
    public void Prova_Letta()
    {
        var o = Opzioni.Leggi(["--crm", "https://org.crm4.dynamics.com", "--prova"], out var errore);
        Assert.NotNull(o);
        Assert.Null(errore);
        Assert.True(o!.Prova);
        Assert.False(o.Scopri);
        Assert.Equal("org.crm4.dynamics.com", o.Crm.Host);
    }

    [Fact]
    public void HostDiversoDallaSandbox_RichiedeConferma() =>
        Assert.True(Opzioni.RichiedeConferma(new Uri("https://prod.crm4.dynamics.com"), "sandbox.crm4.dynamics.com"));

    [Fact]
    public void HostUgualeAllaSandbox_NonRichiedeConferma() =>
        Assert.False(Opzioni.RichiedeConferma(new Uri("https://SANDBOX.crm4.dynamics.com"), "sandbox.crm4.dynamics.com"));

    [Fact]
    public void SandboxNonConfigurata_RichiedeConferma() =>
        Assert.True(Opzioni.RichiedeConferma(new Uri("https://sandbox.crm4.dynamics.com"), null));
}
