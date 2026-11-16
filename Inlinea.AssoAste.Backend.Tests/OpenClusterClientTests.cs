using System.Net;
using System.Text;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public class OpenClusterClientTests
{
    const string Pwd = "pwd-segreta-di-test";

    class Fake(Func<HttpRequestMessage, string?, Task<HttpResponseMessage>> f) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Req, string? Body)> Chiamate = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            var body = r.Content == null ? null : await r.Content.ReadAsStringAsync(ct);
            Chiamate.Add((r, body));
            return await f(r, body);
        }
    }

    static HttpResponseMessage Json(string s, HttpStatusCode c = HttpStatusCode.OK) =>
        new(c) { Content = new StringContent(s, Encoding.UTF8, "application/json") };

    static OpenClusterClient Client(Fake h) => new(new HttpClient(h),
        Options.Create(new OpenClusterOptions { BaseUrl = "https://oc.test/api/", User = "u", Password = Pwd }));

    static readonly SearchRequest Req = new(new SearchFilters { Genere = ["Immobili"], DataAstaDa = "2026-11-12" }, 1, 25, "flexible", null);

    [Fact]
    public async Task LoginPoiRicerca_UsaBearer()
    {
        var h = new Fake((r, _) => Task.FromResult(r.RequestUri!.AbsolutePath.EndsWith("/auth/login")
            ? Json("""{"accessToken":"tok123"}""")
            : Json("""{"total":1,"page":1,"pageSize":25,"rows":[{"id":7,"lotto":"A","prezzobase":1000.5,"total_count":"1"}]}""")));

        var res = await Client(h).CercaAsync(Req, CancellationToken.None);

        Assert.Equal(2, h.Chiamate.Count);
        Assert.Equal("/api/auth/login", h.Chiamate[0].Req.RequestUri!.AbsolutePath);
        Assert.Contains("\"username\":\"u\"", h.Chiamate[0].Body);
        Assert.Equal("/api/searchannunci", h.Chiamate[1].Req.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer", h.Chiamate[1].Req.Headers.Authorization!.Scheme);
        Assert.Equal("tok123", h.Chiamate[1].Req.Headers.Authorization!.Parameter);
        Assert.Contains("\"searchMode\":\"flexible\"", h.Chiamate[1].Body);
        Assert.Contains("\"dataAstaDa\":\"2026-11-12\"", h.Chiamate[1].Body);
        Assert.DoesNotContain("prezzoMin", h.Chiamate[1].Body); // null omessi
        Assert.Equal(1, res.Total);
        Assert.Equal(7, res.Rows[0].Id);
        Assert.Equal(1000.5m, res.Rows[0].PrezzoBase);
        Assert.Equal("1", res.Rows[0].TotalCount);
    }

    [Fact]
    public async Task LoginRifiutato_LanciaOpenClusterException()
    {
        var h = new Fake((_, _) => Task.FromResult(Json("""{"error":"bad pwd-segreta-di-test"}""", HttpStatusCode.Unauthorized)));
        var ex = await Assert.ThrowsAsync<OpenClusterException>(() => Client(h).CercaAsync(Req, CancellationToken.None));
        Assert.DoesNotContain(Pwd, ex.Message);
        Assert.DoesNotContain("bad", ex.Message);
        Assert.Single(h.Chiamate);
    }

    [Fact]
    public async Task Timeout_LanciaOpenClusterException()
    {
        var h = new Fake((_, _) => throw new TaskCanceledException("timeout"));
        await Assert.ThrowsAsync<OpenClusterException>(() => Client(h).CercaAsync(Req, CancellationToken.None));
    }

    [Fact]
    public async Task ErroreRete_LanciaOpenClusterException()
    {
        var h = new Fake((_, _) => throw new HttpRequestException("down"));
        await Assert.ThrowsAsync<OpenClusterException>(() => Client(h).CercaAsync(Req, CancellationToken.None));
    }

    [Fact]
    public async Task RicercaFallita_LanciaOpenClusterException_SenzaCorpoRisposta()
    {
        var h = new Fake((r, _) => Task.FromResult(r.RequestUri!.AbsolutePath.EndsWith("/auth/login")
            ? Json("""{"accessToken":"tok123"}""") : Json("segreto-nel-corpo", HttpStatusCode.BadRequest)));
        var ex = await Assert.ThrowsAsync<OpenClusterException>(() => Client(h).CercaAsync(Req, CancellationToken.None));
        Assert.DoesNotContain("segreto", ex.Message);
        Assert.DoesNotContain("tok123", ex.Message);
    }

    static async Task<SearchResponse> ConRisposta(string rows)
    {
        var h = new Fake((r, _) => Task.FromResult(r.RequestUri!.AbsolutePath.EndsWith("/auth/login")
            ? Json("""{"accessToken":"t"}""") : Json(rows)));
        return await Client(h).CercaAsync(Req, CancellationToken.None);
    }

    [Fact]
    public async Task Risposta_TotalCountNumero_Accettata() =>
        Assert.Equal("42", (await ConRisposta("""{"total":1,"rows":[{"id":1,"total_count":42}]}""")).Rows[0].TotalCount);

    [Fact]
    public async Task Risposta_TotalCountStringa_Accettata() =>
        Assert.Equal("42", (await ConRisposta("""{"total":1,"rows":[{"id":1,"total_count":"42"}]}""")).Rows[0].TotalCount);

    [Fact]
    public async Task Risposta_DataNonIso_NonFallisce()
    {
        var r = (await ConRisposta("""{"total":1,"rows":[{"id":1,"datacaricamento":"boh","datavendita":12345,"pubblicatoil":"2026-01-02T03:04:05Z"}]}""")).Rows[0];
        Assert.Null(r.DataCaricamento);
        Assert.Null(r.DataVendita);
        Assert.NotNull(r.PubblicatoIl);
    }

    [Fact]
    public async Task Risposta_RowsAssente_ListaVuota() =>
        Assert.Empty((await ConRisposta("""{"total":0,"page":1,"pageSize":25}""")).Rows);

    [Fact]
    public async Task Risposta_CampoNullNonNullable_NonFallisce()
    {
        var r = (await ConRisposta("""{"total":1,"rows":[{"id":null,"prezzobase":null,"datacaricamento":null,"idtipologiabene":null}]}""")).Rows[0];
        Assert.Null(r.Id); Assert.Null(r.PrezzoBase);
    }

    [Theory]
    [InlineData("", "u", "p")]
    [InlineData("https://oc.test", " ", "p")]
    [InlineData("https://oc.test", "u", "")]
    public async Task ConfigurazioneVuota_LanciaOpenClusterException_SenzaChiamateHttp(string url, string user, string pwd)
    {
        var h = new Fake((_, _) => throw new InvalidOperationException("non deve essere chiamato"));
        var c = new OpenClusterClient(new HttpClient(h), Options.Create(new OpenClusterOptions { BaseUrl = url, User = user, Password = pwd }));
        await Assert.ThrowsAsync<OpenClusterException>(() => c.CercaAsync(Req, CancellationToken.None));
        Assert.Empty(h.Chiamate);
    }

    [Fact]
    public void Options_ToString_NonMostraLaPassword() =>
        Assert.DoesNotContain("segreto-di-test", new OpenClusterOptions { BaseUrl = "x", User = "u", Password = "segreto-di-test" }.ToString());

    [Fact]
    public async Task CancellazioneDelChiamante_PropagaOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var h = new Fake((_, _) => throw new TaskCanceledException());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(h).CercaAsync(Req, cts.Token));
        await Assert.ThrowsAsync<TaskCanceledException>(() => Client(h).CercaAsync(Req, cts.Token)); // non avvolta
    }
}
