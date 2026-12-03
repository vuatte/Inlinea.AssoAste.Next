using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public class StripeClientTests
{
    static readonly DateTimeOffset Adesso = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    static readonly Guid Incident = Guid.NewGuid();

    class FakeTempo(DateTimeOffset adesso) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => adesso;
    }

    class Fake(Func<HttpRequestMessage, HttpResponseMessage> risposta) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Req, string? Body)> Chiamate = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Chiamate.Add((r, r.Content == null ? null : await r.Content.ReadAsStringAsync(ct)));
            return risposta(r);
        }
    }

    static HttpResponseMessage Json(string s, HttpStatusCode c = HttpStatusCode.OK) =>
        new(c) { Content = new StringContent(s, Encoding.UTF8, "application/json") };

    static StripeClient Client(Fake h, string chiave = "sk_test_x") =>
        new(new HttpClient(h), Options.Create(new StripeOptions { SecretKey = chiave, WebhookSecret = "whsec", UrlPagamento = "https://b/paga" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<StripeClient>.Instance, new FakeTempo(Adesso));

    static SessioneDaCreare Sessione(string? email = "m@test.it") =>
        new(30500, "Ordine T1", "T1", Incident, email, "https://s/ok", "https://s/ko");

    static Dictionary<string, string> Form(string body) =>
        body.Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => Uri.UnescapeDataString(p[0]), p => Uri.UnescapeDataString(p[1].Replace('+', ' ')));

    [Fact]
    public async Task CreaSessione_InviaFormCorretto()
    {
        var h = new Fake(_ => Json("""{"id":"cs_1","url":"https://checkout.stripe.com/c/pay/cs_1"}"""));
        var r = await Client(h).CreaSessione(Sessione(), CancellationToken.None);

        Assert.Equal("cs_1", r.Id);
        Assert.Equal("https://checkout.stripe.com/c/pay/cs_1", r.Url);
        var (req, body) = Assert.Single(h.Chiamate);
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal("https://api.stripe.com/v1/checkout/sessions", req.RequestUri!.ToString());
        Assert.Equal("Bearer", req.Headers.Authorization!.Scheme);
        Assert.Equal("sk_test_x", req.Headers.Authorization.Parameter);
        Assert.True(Guid.TryParse(Assert.Single(req.Headers.GetValues("Idempotency-Key")), out _));
        var f = Form(body!);
        Assert.Equal("payment", f["mode"]);
        Assert.Equal("card", f["payment_method_types[0]"]); // solo carta: nessun metodo a conferma differita
        Assert.Equal("eur", f["line_items[0][price_data][currency]"]);
        Assert.Equal("30500", f["line_items[0][price_data][unit_amount]"]);
        Assert.Equal("1", f["line_items[0][quantity]"]);
        Assert.Equal("Ordine T1", f["line_items[0][price_data][product_data][name]"]);
        Assert.Equal("m@test.it", f["customer_email"]);
        Assert.Equal(Incident.ToString(), f["client_reference_id"]);
        Assert.Equal(Incident.ToString(), f["metadata[incidentId]"]);
        Assert.Equal("T1", f["metadata[ticket]"]);
        Assert.Equal("https://s/ok", f["success_url"]);
        Assert.Equal("https://s/ko", f["cancel_url"]);
        Assert.Equal((Adesso.ToUnixTimeSeconds() + 82800).ToString(), f["expires_at"]); // 23 h
    }

    [Fact]
    public async Task CreaSessione_ChiamateDiverse_IdempotencyKeyDiversa()
    {
        var h = new Fake(_ => Json("""{"id":"cs_1","url":"u"}"""));
        var c = Client(h);
        await c.CreaSessione(Sessione(), CancellationToken.None);
        await c.CreaSessione(Sessione(), CancellationToken.None);
        Assert.NotEqual(h.Chiamate[0].Req.Headers.GetValues("Idempotency-Key").Single(), h.Chiamate[1].Req.Headers.GetValues("Idempotency-Key").Single());
    }

    [Fact]
    public async Task CreaSessione_EmailNull_NonInviaCustomerEmail()
    {
        var h = new Fake(_ => Json("""{"id":"cs_1","url":"u"}"""));
        await Client(h).CreaSessione(Sessione(null), CancellationToken.None);
        Assert.DoesNotContain("customer_email", h.Chiamate[0].Body);
    }

    [Fact]
    public async Task CreaSessione_Errore4xx_StripeExceptionConMessaggioStripe()
    {
        var h = new Fake(_ => Json("""{"error":{"message":"Importo non valido"}}""", HttpStatusCode.BadRequest));
        var e = await Assert.ThrowsAsync<StripeException>(() => Client(h).CreaSessione(Sessione(), CancellationToken.None));
        Assert.Contains("Importo non valido", e.Message);
        Assert.DoesNotContain("sk_test_x", e.Message);
    }

    [Fact]
    public async Task CreaSessione_RispostaSenzaUrl_StripeException()
    {
        var h = new Fake(_ => Json("""{"id":"cs_1"}"""));
        await Assert.ThrowsAsync<StripeException>(() => Client(h).CreaSessione(Sessione(), CancellationToken.None));
    }

    [Fact]
    public async Task CreaSessione_RetePersa_StripeExceptionConCausa()
    {
        var h = new Fake(_ => throw new HttpRequestException("down"));
        var e = await Assert.ThrowsAsync<StripeException>(() => Client(h).CreaSessione(Sessione(), CancellationToken.None));
        Assert.IsType<HttpRequestException>(e.InnerException);
    }

    [Fact]
    public async Task ScadiSessione_PostExpire()
    {
        var h = new Fake(_ => Json("""{"id":"cs_1","status":"expired"}"""));
        await Client(h).ScadiSessione("cs_1", CancellationToken.None);
        var (req, _) = Assert.Single(h.Chiamate);
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal("https://api.stripe.com/v1/checkout/sessions/cs_1/expire", req.RequestUri!.ToString());
        Assert.Equal("sk_test_x", req.Headers.Authorization!.Parameter);
    }

    [Fact]
    public async Task ScadiSessione_GiaScadutaOCompletata_NessunaEccezione()
    {
        var h = new Fake(_ => Json("""{"error":{"message":"Session is not open"}}""", HttpStatusCode.BadRequest));
        await Client(h).ScadiSessione("cs_1", CancellationToken.None);
    }

    [Fact]
    public async Task ScadiSessione_Errore500_StripeException()
    {
        var h = new Fake(_ => Json("""{"error":{"message":"boom"}}""", HttpStatusCode.InternalServerError));
        await Assert.ThrowsAsync<StripeException>(() => Client(h).ScadiSessione("cs_1", CancellationToken.None));
    }

    [Fact]
    public async Task SegretoMancante_StripeException()
    {
        var h = new Fake(_ => Json("{}"));
        var c = Client(h, chiave: "");
        await Assert.ThrowsAsync<StripeException>(() => c.CreaSessione(Sessione(), CancellationToken.None));
        await Assert.ThrowsAsync<StripeException>(() => c.ScadiSessione("cs_1", CancellationToken.None));
        Assert.Empty(h.Chiamate);
    }
}
