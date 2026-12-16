using System.Net;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace Inlinea.AssoAste.Backend.Tests;

public class LimitiEndpointAnonimiTests
{
    /// <summary>App minima con la policy vera di Program.cs; l'IP del client arriva da un'intestazione di test.</summary>
    static async Task<WebApplication> Avvia()
    {
        var b = WebApplication.CreateBuilder();
        b.WebHost.UseTestServer();
        EndpointAnonimi.AggiungiLimiti(b.Services);
        var app = b.Build();
        app.Use((ctx, next) => { ctx.Connection.RemoteIpAddress = IPAddress.Parse(ctx.Request.Headers["X-Ip-Test"]!); return next(); });
        app.UseRateLimiter();
        app.MapGet("/paga/{codice}", () => Results.StatusCode(303)).RequireRateLimiting(EndpointAnonimi.PolicyPaga);
        app.MapGet("/firma/{codice}", () => Results.StatusCode(303)).RequireRateLimiting(EndpointAnonimi.PolicyFirma);
        await app.StartAsync();
        return app;
    }

    static Task<HttpResponseMessage> Get(HttpClient c, string ip, string path = "/paga/x")
    {
        var r = new HttpRequestMessage(HttpMethod.Get, path);
        r.Headers.Add("X-Ip-Test", ip);
        return c.SendAsync(r);
    }

    [Fact]
    public async Task Paga_OltreDieciAlMinutoDalloStessoIp_429()
    {
        await using var app = await Avvia();
        var c = app.GetTestClient();
        for (var n = 0; n < 10; n++) Assert.Equal(HttpStatusCode.SeeOther, (await Get(c, "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Get(c, "203.0.113.1")).StatusCode);
        // Il limite è per IP: un altro client passa.
        Assert.Equal(HttpStatusCode.SeeOther, (await Get(c, "203.0.113.2")).StatusCode);
    }

    [Fact]
    public async Task Firma_LimiteSeparatoDaPaga()
    {
        await using var app = await Avvia();
        var c = app.GetTestClient();
        for (var n = 0; n < 10; n++) await Get(c, "203.0.113.1");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Get(c, "203.0.113.1")).StatusCode);
        // Stesso IP (es. ufficio dietro NAT): /paga esaurito non blocca /firma, che ha il suo limite.
        for (var n = 0; n < 10; n++) Assert.Equal(HttpStatusCode.SeeOther, (await Get(c, "203.0.113.1", "/firma/x")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Get(c, "203.0.113.1", "/firma/x")).StatusCode);
    }
}
