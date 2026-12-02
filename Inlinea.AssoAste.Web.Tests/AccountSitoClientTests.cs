using System.Net;
using System.Text;
using Inlinea.AssoAste.Services;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Web.Tests;

public class AccountSitoClientTests
{
    sealed class HandlerFinto(HttpStatusCode status, string corpo) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Richiesta, string? Corpo)> Ricevute { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Ricevute.Add((r, r.Content is null ? null : await r.Content.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        }
    }

    static (AccountSito, HandlerFinto) Crea(HttpStatusCode status, string corpo = "{}")
    {
        var h = new HandlerFinto(status, corpo);
        var http = new HttpClient(h) { BaseAddress = new Uri("https://be.test/api/") };
        return (new AccountSito(http, Options.Create(new BackendOptions { BaseUrl = "https://be.test/api/", Token = "tok-segreto" })), h);
    }

    [Fact]
    public async Task Login_200_UtenteEChiamataConBearer()
    {
        var stamp = Guid.NewGuid();
        var (a, h) = Crea(HttpStatusCode.OK, $"{{\"id\":7,\"nome\":\"Ada\",\"cognome\":\"Rossi\",\"email\":\"a@x.it\",\"stamp\":\"{stamp}\"}}");
        var u = await a.Login("a@x.it", "pw", default);
        Assert.Equal(new UtenteSito(7, "Ada", "Rossi", "a@x.it", stamp), u);
        var (r, corpo) = h.Ricevute.Single();
        Assert.Equal("/api/sito/account/login", r.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer tok-segreto", r.Headers.Authorization!.ToString());
        Assert.Contains("\"email\":\"a@x.it\"", corpo);
    }

    [Fact]
    public async Task Consensi_LeggeTipiConFlag()
    {
        var (a, h) = Crea(HttpStatusCode.OK, "[{\"id\":2,\"descrizione\":\"News\",\"obbligatorio\":false,\"newsletter\":true,\"attivo\":false}]");
        Assert.Equal([new ConsensoSito(2, "News", false, true, false)], await a.Consensi(default));
        Assert.Equal("/api/sito/account/consensi", h.Ricevute.Single().Richiesta.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Pratiche_LeggeEnumComeStringhe()
    {
        var id = Guid.NewGuid();
        var (a, h) = Crea(HttpStatusCode.OK, $$"""
            [{"id":"{{id}}","numero":"CAS-00650","creataIl":"2026-11-20T10:00:00Z","prodotti":["Analisi"],"ruolo":null,"stato":"In attesa di attivazione",
              "statoFinale":false,"contratto":"Firmato","metodoPagamento":"Bonifico","statoPagamento":"ContabileRespinta","motivoRespinta":"Illeggibile",
              "contrattoScaricabile":true,"contabileCaricabile":true,"firmabile":false}]
            """);
        var p = Assert.Single(await a.Pratiche(7, default));
        Assert.Equal((id, "Firmato", "Bonifico", "ContabileRespinta", "Illeggibile"), (p.Id, p.Contratto, p.MetodoPagamento, p.StatoPagamento, p.MotivoRespinta));
        Assert.Equal("/api/sito/account/utenti/7/pratiche", h.Ricevute.Single().Richiesta.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ContrattoPratica_404_Null()
    {
        var (a, _) = Crea(HttpStatusCode.NotFound, "");
        Assert.Null(await a.ContrattoPratica(7, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task ContrattoPratica_200_ContenutoMimeENome()
    {
        var h = new HandlerFile();
        var http = new HttpClient(h) { BaseAddress = new Uri("https://be.test/api/") };
        var a = new AccountSito(http, Options.Create(new BackendOptions { BaseUrl = "https://be.test/api/", Token = "t" }));
        var id = Guid.NewGuid();
        var f = await a.ContrattoPratica(7, id, default);
        Assert.NotNull(f);
        Assert.Equal(("%PDF", "application/pdf", "Modulo Ordine CAS-00650.pdf"), (System.Text.Encoding.ASCII.GetString(f.Contenuto), f.Mime, f.NomeFile));
        Assert.Equal($"/api/sito/account/utenti/7/pratiche/{id}/contratto", h.Uri!.AbsolutePath);
    }

    sealed class HandlerFile : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Uri = r.RequestUri;
            var c = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF"));
            c.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
            c.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("attachment") { FileName = "\"Modulo Ordine CAS-00650.pdf\"" };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = c });
        }
    }

    [Fact]
    public async Task CaricaContabile_400_LanciaConMessaggio()
    {
        var (a, _) = Crea(HttpStatusCode.BadRequest, "{\"message\":\"La richiesta risulta già pagata.\"}");
        var e = await Assert.ThrowsAsync<AccountNonValidoException>(() => a.CaricaContabile(7, Guid.NewGuid(), "c.pdf", new MemoryStream([1]), default));
        Assert.Equal("La richiesta risulta già pagata.", e.Message);
    }

    [Fact]
    public async Task CaricaContabile_404_PraticaNonTrovata()
    {
        var (a, _) = Crea(HttpStatusCode.NotFound, "");
        var e = await Assert.ThrowsAsync<AccountNonValidoException>(() => a.CaricaContabile(7, Guid.NewGuid(), "c.pdf", new MemoryStream([1]), default));
        Assert.Equal("Pratica non trovata.", e.Message);
    }

    [Fact]
    public async Task CaricaContabile_InviaMultipartConCampoFile()
    {
        var (a, h) = Crea(HttpStatusCode.NoContent, "");
        var id = Guid.NewGuid();
        await a.CaricaContabile(7, id, "contabile.pdf", new MemoryStream(Encoding.ASCII.GetBytes("%PDF")), default);
        var (r, corpo) = h.Ricevute.Single();
        Assert.Equal($"/api/sito/account/utenti/7/pratiche/{id}/contabile", r.RequestUri!.AbsolutePath);
        Assert.Contains("name=file", corpo);
        Assert.Contains("filename=contabile.pdf", corpo);
    }

    [Fact]
    public async Task Login_401_Null()
    {
        var (a, _) = Crea(HttpStatusCode.Unauthorized, "{\"message\":\"no\"}");
        Assert.Null(await a.Login("a@x.it", "pw", default));
    }

    [Fact]
    public async Task Registra_400_LanciaConMessaggio()
    {
        var (a, _) = Crea(HttpStatusCode.BadRequest, "{\"message\":\"Email già registrata.\"}");
        var d = new DatiRegistrazione("A", "B", "a@x.it", null, null, "pw", new Dictionary<int, bool> { [1] = true });
        var e = await Assert.ThrowsAsync<AccountNonValidoException>(() => a.Registra(d, default));
        Assert.Equal("Email già registrata.", e.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>errore</html>")]
    public async Task Registra_400_CorpoVuotoONonJson_MessaggioDiRipiego(string corpo)
    {
        var (a, _) = Crea(HttpStatusCode.BadRequest, corpo);
        var d = new DatiRegistrazione("A", "B", "a@x.it", null, null, "pw", new Dictionary<int, bool> { [1] = true });
        var e = await Assert.ThrowsAsync<AccountNonValidoException>(() => a.Registra(d, default));
        Assert.Equal("Dati non validi.", e.Message);
    }

    [Fact]
    public async Task Registra_202_Ok_SuPercorsoRegistrazione()
    {
        var (a, h) = Crea(HttpStatusCode.Accepted, "");
        await a.Registra(new DatiRegistrazione("A", "B", "a@x.it", null, null, "pw", new Dictionary<int, bool> { [1] = true }), default);
        Assert.Equal("/api/sito/account/registrazione", h.Ricevute.Single().Richiesta.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ConsumaToken_400_Null()
    {
        var (a, _) = Crea(HttpStatusCode.BadRequest, "{\"message\":\"scaduto\"}");
        Assert.Null(await a.ConsumaToken("t", "MagicLink", null, default));
    }

    [Fact]
    public async Task Profilo_404_Null_E_500_BackendSitoException()
    {
        var (a, _) = Crea(HttpStatusCode.NotFound);
        Assert.Null(await a.Profilo(1, default));
        var (b, _) = Crea(HttpStatusCode.InternalServerError);
        await Assert.ThrowsAsync<BackendSitoException>(() => b.Profilo(1, default));
    }

    [Fact]
    public async Task CambiaPassword_204_True_400_False()
    {
        var (a, h) = Crea(HttpStatusCode.NoContent, "");
        Assert.True(await a.CambiaPassword(3, "x", "y", default));
        Assert.Equal("/api/sito/account/utenti/3/password", h.Ricevute.Single().Richiesta.RequestUri!.AbsolutePath);
        var (b, _) = Crea(HttpStatusCode.BadRequest, "{\"message\":\"no\"}");
        Assert.False(await b.CambiaPassword(3, "x", "y", default));
    }

    [Fact]
    public async Task RichiediReset_Accepted_ChiamaRecuperoPassword()
    {
        var (a, h) = Crea(HttpStatusCode.Accepted, "");
        await a.RichiediReset("a@x.it", default);
        Assert.Equal("/api/sito/account/recupero-password", h.Ricevute.Single().Richiesta.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task UrlFirma_200_LeggeUrl()
    {
        var (a, h) = Crea(HttpStatusCode.OK, "{\"url\":\"https://demo.docusign.net/x\"}");
        var id = Guid.NewGuid();
        Assert.Equal("https://demo.docusign.net/x", await a.UrlFirma(7, id, default));
        Assert.Equal($"/api/sito/account/utenti/7/pratiche/{id}/firma", h.Ricevute.Single().Richiesta.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task UrlFirma_404_PraticaNonTrovata()
    {
        var (a, _) = Crea(HttpStatusCode.NotFound, "");
        var e = await Assert.ThrowsAsync<AccountNonValidoException>(() => a.UrlFirma(7, Guid.NewGuid(), default));
        Assert.Equal("Pratica non trovata.", e.Message);
    }

    [Fact]
    public async Task UrlFirma_400_LanciaConMessaggio()
    {
        var (a, _) = Crea(HttpStatusCode.BadRequest, "{\"message\":\"DocuSign non raggiungibile.\"}");
        var e = await Assert.ThrowsAsync<AccountNonValidoException>(() => a.UrlFirma(7, Guid.NewGuid(), default));
        Assert.Equal("DocuSign non raggiungibile.", e.Message);
    }
}
