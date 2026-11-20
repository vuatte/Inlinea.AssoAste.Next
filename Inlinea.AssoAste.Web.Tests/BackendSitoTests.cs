using System.Net;
using System.Text;
using Inlinea.AssoAste.Services;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Web.Tests;

public class BackendSitoTests
{
    /// <summary>Handler finto: registra le richieste e risponde con status/corpo scelti dal test.</summary>
    sealed class HandlerFinto(HttpStatusCode status, string corpo) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Richiesta, string? Corpo)> Ricevute { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Ricevute.Add((r, r.Content is null ? null : await r.Content.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        }
    }

    static (BackendSito, HandlerFinto) Crea(HttpStatusCode status = HttpStatusCode.OK, string corpo = "[]")
    {
        var h = new HandlerFinto(status, corpo);
        var http = new HttpClient(h) { BaseAddress = new Uri("https://be.test/api/") };
        return (new BackendSito(http, Options.Create(new BackendOptions { BaseUrl = "https://be.test/api/", Token = "tok-segreto" })), h);
    }

    [Fact]
    public async Task CercaContatto_FiltroConApiceRaddoppiato()
    {
        var id = Guid.NewGuid();
        var (b, h) = Crea(corpo: $"[{{\"contactid\":\"{id}\"}}]");
        Assert.Equal(id, await b.CercaContattoPerEmail("o'brien@x.it", default));
        var uri = h.Ricevute.Single().Richiesta.RequestUri!;
        Assert.Equal("/api/contact", uri.AbsolutePath);
        Assert.Equal("emailaddress1 eq 'o''brien@x.it'", Uri.UnescapeDataString(uri.Query.Replace("?filter=", "")));
    }

    [Fact]
    public async Task CercaContatto_Nessuno_Null()
    {
        var (b, _) = Crea(corpo: "[]");
        Assert.Null(await b.CercaContattoPerEmail("x@x.it", default));
    }

    [Fact]
    public async Task CreaContatto_CampiDelContrattoCrm()
    {
        var id = Guid.NewGuid();
        var (b, h) = Crea(HttpStatusCode.Created, $"{{\"contactid\":\"{id}\"}}");
        Assert.Equal(id, await b.CreaContatto(new NuovoContatto("Mario", "Rossi", "m@x.it", "333"), default));
        var corpo = h.Ricevute.Single().Corpo!;
        Assert.Contains("\"firstname\":\"Mario\"", corpo);
        Assert.Contains("\"lastname\":\"Rossi\"", corpo);
        Assert.Contains("\"emailaddress1\":\"m@x.it\"", corpo);
        Assert.Contains("\"mobilephone\":\"333\"", corpo);
        Assert.Contains("\"customertypecode\":1", corpo);
    }

    [Fact]
    public async Task CreaRichiesta_UsaIlBindDelContatto()
    {
        var contatto = Guid.NewGuid();
        var id = Guid.NewGuid();
        var (b, h) = Crea(HttpStatusCode.Created, $"{{\"incidentid\":\"{id}\"}}");
        Assert.Equal(id, await b.CreaRichiesta(new NuovaRichiesta(contatto, "Richiesta informazioni", "desc", 3, 100001), default));
        var (r, corpo) = h.Ricevute.Single();
        Assert.Equal("/api/incident", r.RequestUri!.AbsolutePath);
        Assert.Contains($"\"customerid_contact@odata.bind\":\"/contacts({contatto})\"", corpo);
        Assert.Contains("\"caseorigincode\":3", corpo);
        Assert.Contains("\"casetypecode\":100001", corpo);
        Assert.Contains("\"title\":\"Richiesta informazioni\"", corpo);
    }

    [Fact]
    public async Task InviaEmail_CodiceEValori()
    {
        var (b, h) = Crea(corpo: "{\"inviata\":true}");
        var inc = Guid.NewGuid();
        await b.InviaEmail("contatti-staff", new Dictionary<string, string?> { ["Utente.Email"] = "m@x.it" }, inc, default);
        var (r, corpo) = h.Ricevute.Single();
        Assert.Equal("/api/email/invia", r.RequestUri!.AbsolutePath);
        Assert.Contains("\"codice\":\"contatti-staff\"", corpo);
        Assert.Contains("\"Utente.Email\":\"m@x.it\"", corpo);
        Assert.Contains($"\"incidentId\":\"{inc}\"", corpo);
    }

    [Fact]
    public async Task InviaEmail_NonInviata_Lancia()
    {
        var (b, _) = Crea(corpo: "{\"inviata\":false,\"avviso\":\"Modello disattivato\"}");
        await Assert.ThrowsAsync<BackendSitoException>(() => b.InviaEmail("contatti-staff", new Dictionary<string, string?>(), null, default));
    }

    [Fact]
    public async Task Chiamate_UsanoBearerDelToken()
    {
        var (b, h) = Crea();
        await b.CercaContattoPerEmail("x@x.it", default);
        var auth = h.Ricevute.Single().Richiesta.Headers.Authorization!;
        Assert.Equal("Bearer", auth.Scheme);
        Assert.Equal("tok-segreto", auth.Parameter);
    }

    sealed class HandlerCheLancia(Exception e) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => throw e;
    }

    [Theory]
    [InlineData("rete")]
    [InlineData("timeout")]
    public async Task BackendIrraggiungibile_DiventaBackendSitoException(string caso)
    {
        Exception e = caso == "rete" ? new HttpRequestException("Connessione rifiutata (be.test:443)") : new TaskCanceledException("timeout");
        var b = new BackendSito(new HttpClient(new HandlerCheLancia(e)) { BaseAddress = new Uri("https://be.test/api/") }, Options.Create(new BackendOptions { Token = "t" }));
        var ex = await Assert.ThrowsAsync<BackendSitoException>(() => b.CercaContattoPerEmail("mario@x.it", default));
        Assert.DoesNotContain("mario@x.it", ex.Message);
    }

    [Fact]
    public async Task RispostaNonJson_DiventaBackendSitoException()
    {
        var (b, _) = Crea(corpo: "<html>proxy</html>");
        await Assert.ThrowsAsync<BackendSitoException>(() => b.CercaContattoPerEmail("x@x.it", default));
    }

    [Fact]
    public async Task BaseUrlNonConfigurato_DiventaBackendSitoException()
    {
        var b = new BackendSito(new HttpClient(new HandlerFinto(HttpStatusCode.OK, "[]")), Options.Create(new BackendOptions()));
        await Assert.ThrowsAsync<BackendSitoException>(() => b.CercaContattoPerEmail("x@x.it", default));
    }

    [Fact]
    public async Task Errore500_LanciaSenzaCorpoNeTokenNelMessaggio()
    {
        var (b, _) = Crea(HttpStatusCode.InternalServerError, "{\"dettaglio\":\"stack interno\"}");
        var ex = await Assert.ThrowsAsync<BackendSitoException>(() => b.CreaContatto(new NuovoContatto("a", "b", "c@x.it", null), default));
        Assert.Contains("500", ex.Message);
        Assert.DoesNotContain("stack interno", ex.Message);
        Assert.DoesNotContain("tok-segreto", ex.Message);
    }
}
