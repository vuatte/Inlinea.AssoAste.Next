using System.Net;
using System.Text;
using System.Text.Json;
using Inlinea.AssoAste.Import;

namespace Inlinea.AssoAste.Backend.Tests.Import;

public class CrmClientTests
{
    sealed class HandlerFinto(Func<HttpRequestMessage, string> risposta) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Richieste { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Richieste.Add(r);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(risposta(r), Encoding.UTF8, "application/json") });
        }
    }

    [Fact]
    public async Task Leggi_SegueNextLink_SoloGet_ConToken()
    {
        var h = new HandlerFinto(r => r.RequestUri!.Query.Contains("pagina=2")
            ? """{"value":[{"n":3}]}"""
            : """{"value":[{"n":1},{"n":2}],"@odata.nextLink":"https://org.crm4.dynamics.com/api/data/v9.2/contacts?pagina=2"}""");
        var crm = new CrmClient(new HttpClient(h) { BaseAddress = new Uri("https://org.crm4.dynamics.com/") }, _ => Task.FromResult("tok"));

        var numeri = new List<int>();
        await foreach (var e in crm.Leggi("contacts", "$select=n", default)) numeri.Add(e.GetProperty("n").GetInt32());

        Assert.Equal([1, 2, 3], numeri);
        Assert.Equal(2, h.Richieste.Count);
        Assert.All(h.Richieste, r => Assert.Equal(HttpMethod.Get, r.Method));
        Assert.All(h.Richieste, r => Assert.Equal("Bearer tok", r.Headers.Authorization!.ToString()));
        Assert.StartsWith("https://org.crm4.dynamics.com/api/data/v9.2/contacts?", h.Richieste[0].RequestUri!.ToString());
    }

    [Fact]
    public void CrmClient_EUnaFonteCrm() => Assert.True(typeof(IFonteCrm).IsAssignableFrom(typeof(CrmClient)));
}
