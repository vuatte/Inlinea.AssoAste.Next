using Inlinea.AssoAste.Code;
using Inlinea.AssoAste.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Inlinea.AssoAste.Web.Tests;

/// <summary>Pagine solo di test (non esistono nel sito): login in sessione e pagina protetta.</summary>
[Route("test-sessione")]
public class SessioneTestController : Controller
{
    [HttpGet("accedi")]
    public async Task<IActionResult> Accedi()
    {
        await SessioneSito.Accedi(HttpContext, new UtenteSito(5, "Ada", "Rossi", "a@x.it", SessioneTests.StampOriginale));
        return Ok();
    }

    [Authorize, HttpGet("protetta")]
    public IActionResult Protetta() => Ok("riservata");
}

public class SessioneTests
{
    public static readonly Guid StampOriginale = Guid.Parse("11111111-1111-1111-1111-111111111111");

    sealed class OrologioFinto : TimeProvider
    {
        public DateTimeOffset Ora { get; set; } = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Ora;
    }

    sealed class AccountFinto : IAccountSito
    {
        public ProfiloSito? Esito { get; set; }
        public bool Giu { get; set; }
        public int Chiamate { get; set; }
        public Task<ProfiloSito?> Profilo(int id, CancellationToken ct)
        {
            Chiamate++;
            return Giu ? throw new BackendSitoException("giù") : Task.FromResult(Esito);
        }
        public Task<UtenteSito?> Login(string email, string password, CancellationToken ct) => throw new NotSupportedException();
        public Task RichiediMagicLink(string email, CancellationToken ct) => throw new NotSupportedException();
        public Task Registra(DatiRegistrazione d, CancellationToken ct) => throw new NotSupportedException();
        public Task RichiediReset(string email, CancellationToken ct) => throw new NotSupportedException();
        public Task<UtenteSito?> ConsumaToken(string token, string scopo, string? nuovaPassword, CancellationToken ct) => throw new NotSupportedException();
        public Task AggiornaProfilo(int id, DatiProfilo d, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> CambiaPassword(int id, string attuale, string nuova, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ConsensoSito>> Consensi(CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PraticaSito>> Pratiche(int id, CancellationToken ct) => throw new NotSupportedException();
        public Task<FileScaricato?> ContrattoPratica(int id, Guid praticaId, CancellationToken ct) => throw new NotSupportedException();
        public Task CaricaContabile(int id, Guid praticaId, string nomeFile, Stream contenuto, CancellationToken ct) => throw new NotSupportedException();
        public Task<string?> UrlFirma(int id, Guid praticaId, CancellationToken ct) => throw new NotSupportedException();
    }

    static ProfiloSito Profilo(Guid stamp, bool attivo = true) => new(5, "Ada", "Rossi", "a@x.it", null, null, [], stamp, attivo);

    static (SitoFactory, HttpClient, AccountFinto, OrologioFinto) Crea()
    {
        var account = new AccountFinto { Esito = Profilo(StampOriginale) };
        var orologio = new OrologioFinto();
        var f = new SitoFactory
        {
            Servizi = s =>
            {
                s.AddSingleton<IAccountSito>(account);
                s.AddSingleton<TimeProvider>(orologio);
                s.AddControllersWithViews().AddApplicationPart(typeof(SessioneTestController).Assembly);
            },
        };
        return (f, f.Client(), account, orologio);
    }

    [Fact]
    public async Task SenzaCookie_RedirectAlLogin()
    {
        var (f, c, _, _) = Crea();
        using var _f = f;
        var r = await c.GetAsync("/test-sessione/protetta");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("https://localhost/Account/Login", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Cookie_HttpOnlySecureLax()
    {
        var (f, c, _, _) = Crea();
        using var _f = f;
        var r = await c.GetAsync("/test-sessione/accedi");
        var cookie = r.Headers.GetValues("Set-Cookie").Single(h => h.Contains(".AspNetCore.Cookies"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EntroDieciMinuti_NessunaRiconvalida()
    {
        var (f, c, account, orologio) = Crea();
        using var _f = f;
        await c.GetAsync("/test-sessione/accedi");
        orologio.Ora += TimeSpan.FromMinutes(9);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await c.GetAsync("/test-sessione/protetta")).StatusCode);
        Assert.Equal(0, account.Chiamate);
    }

    [Fact]
    public async Task CookieScaduto10Minuti_StampCambiato_Logout()
    {
        var (f, c, account, orologio) = Crea();
        using var _f = f;
        await c.GetAsync("/test-sessione/accedi");
        account.Esito = Profilo(Guid.NewGuid());
        orologio.Ora += TimeSpan.FromMinutes(11);
        var r = await c.GetAsync("/test-sessione/protetta");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("https://localhost/Account/Login", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task StampUguale_RiconvalidaEMantiene()
    {
        var (f, c, account, orologio) = Crea();
        using var _f = f;
        await c.GetAsync("/test-sessione/accedi");
        orologio.Ora += TimeSpan.FromMinutes(11);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await c.GetAsync("/test-sessione/protetta")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await c.GetAsync("/test-sessione/protetta")).StatusCode);
        Assert.Equal(1, account.Chiamate); // la seconda richiesta usa il cookie rinnovato
    }

    [Fact]
    public async Task UtenteDisattivato_Logout()
    {
        var (f, c, account, orologio) = Crea();
        using var _f = f;
        await c.GetAsync("/test-sessione/accedi");
        account.Esito = Profilo(StampOriginale, attivo: false);
        orologio.Ora += TimeSpan.FromMinutes(11);
        var r = await c.GetAsync("/test-sessione/protetta");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("https://localhost/Account/Login", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task ProfiloInesistente_Logout()
    {
        var (f, c, account, orologio) = Crea();
        using var _f = f;
        await c.GetAsync("/test-sessione/accedi");
        account.Esito = null;
        orologio.Ora += TimeSpan.FromMinutes(11);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, (await c.GetAsync("/test-sessione/protetta")).StatusCode);
    }

    [Fact]
    public async Task BackendGiu_SessioneMantenuta()
    {
        var (f, c, account, orologio) = Crea();
        using var _f = f;
        await c.GetAsync("/test-sessione/accedi");
        account.Giu = true;
        orologio.Ora += TimeSpan.FromMinutes(11);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await c.GetAsync("/test-sessione/protetta")).StatusCode);
        Assert.Equal(1, account.Chiamate);
    }

    [Fact]
    public async Task BackendGiu_RitentaDopoCircaUnMinuto()
    {
        var (f, c, account, orologio) = Crea();
        using var _f = f;
        await c.GetAsync("/test-sessione/accedi");
        account.Giu = true;
        orologio.Ora += TimeSpan.FromMinutes(11);
        await c.GetAsync("/test-sessione/protetta");
        await c.GetAsync("/test-sessione/protetta");
        Assert.Equal(1, account.Chiamate);
        orologio.Ora += TimeSpan.FromSeconds(90);
        await c.GetAsync("/test-sessione/protetta");
        Assert.Equal(2, account.Chiamate);
    }
}
