using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public class DocuSignClientTests
{
    static readonly RSA Rsa = RSA.Create(2048);
    static readonly string ChiavePrivata = Rsa.ExportRSAPrivateKeyPem();
    const string Token = "access-token-segreto";
    static readonly Guid Contatto = Guid.NewGuid();
    static readonly FirmatarioBusta Firmatario = new(Contatto, "Mario Rossi", "mario@test.it");

    class Fake(Func<HttpRequestMessage, string?, HttpResponseMessage?> speciale) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Req, string? Body)> Chiamate = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            var body = r.Content == null ? null : await r.Content.ReadAsStringAsync(ct);
            Chiamate.Add((r, body));
            var path = r.RequestUri!.AbsolutePath;
            if (path == "/oauth/token") return Json($$"""{"access_token":"{{Token}}","expires_in":3600}""");
            if (path == "/oauth/userinfo") return Json("""{"accounts":[{"account_id":"altro","base_uri":"https://x.test"},{"account_id":"acc-1","base_uri":"https://demo.docusign.net"}]}""");
            return speciale(r, body) ?? Json("""{"envelopeId":"env-1"}""");
        }
        public int Token_ => Chiamate.Count(c => c.Req.RequestUri!.AbsolutePath == "/oauth/token");
    }

    static HttpResponseMessage Json(string s, HttpStatusCode c = HttpStatusCode.OK) =>
        new(c) { Content = new StringContent(s, Encoding.UTF8, "application/json") };

    static DocuSignClient Client(Fake h, TimeProvider? t = null) => new(new HttpClient(h), Options.Create(new DocuSignOptions
    {
        AuthServer = "account-d.docusign.com", IntegrationKey = "ik", UserId = "uid", AccountId = "acc-1", Scope = "signature impersonation",
        PrivateKey = ChiavePrivata, StripeGatewayId = "gw-1", HmacKey = "hk", UrlWebhook = "https://hook.test/webhooks/docusign",
    }), new DocuSignTokenCache(), t);

    static BustaDaInviare Busta(decimal? importo) => new("Modulo Ordine T1", [1, 2, 3], Firmatario, importo, "T1", "Oggetto", "Testo", true);

    [Fact]
    public void Hmac_FirmaCorretta_Valida_AltrimentiNo()
    {
        var corpo = "{\"event\":\"envelope-completed\"}"u8.ToArray();
        var firma = Convert.ToBase64String(HMACSHA256.HashData("chiave"u8, corpo));
        Assert.True(DocuSignHmac.Valida(corpo, ["altra", firma], "chiave"));
        Assert.False(DocuSignHmac.Valida(corpo, [firma], "sbagliata"));
        Assert.False(DocuSignHmac.Valida(corpo, [], "chiave"));
        Assert.False(DocuSignHmac.Valida(corpo, [firma], ""));
    }

    [Fact]
    public async Task CreaBusta_Carta_ConCampoPagamentoStripe()
    {
        var h = new Fake((_, _) => null);
        var id = await Client(h).CreaBusta(Busta(381.60m), CancellationToken.None);

        Assert.Equal("env-1", id);
        var tok = h.Chiamate[0];
        Assert.Contains("grant_type=urn%3Aietf%3Aparams%3Aoauth%3Agrant-type%3Ajwt-bearer", tok.Body);
        var creazione = h.Chiamate[^1];
        Assert.Equal("https://demo.docusign.net/restapi/v2.1/accounts/acc-1/envelopes", creazione.Req.RequestUri!.ToString());
        Assert.Equal(Token, creazione.Req.Headers.Authorization!.Parameter);

        var j = JsonNode.Parse(creazione.Body!)!;
        Assert.Equal("sent", (string?)j["status"]);
        Assert.Equal("Oggetto", (string?)j["emailSubject"]);
        Assert.Equal("Testo", (string?)j["emailBlurb"]);
        var s = j["recipients"]!["signers"]![0]!;
        Assert.Equal(Contatto.ToString(), (string?)s["clientUserId"]);
        Assert.Equal("/f/", (string?)s["tabs"]!["signHereTabs"]![0]!["anchorString"]);
        Assert.Equal("/p/", (string?)s["tabs"]!["numberTabs"]![0]!["anchorString"]);
        Assert.Equal("381.60", (string?)s["tabs"]!["numberTabs"]![0]!["value"]);
        var formula = s["tabs"]!["formulaTabs"]![0]!;
        // Verificato in demo: con anchorString DocuSign scarta paymentDetails in silenzio; serve la posizione fissa.
        Assert.Null(formula["anchorString"]);
        Assert.Equal("1", (string?)formula["documentId"]);
        Assert.Equal("1", (string?)formula["pageNumber"]);
        Assert.Equal("true", (string?)formula["hidden"]);
        var pd = formula["paymentDetails"]!;
        Assert.Equal("gw-1", (string?)pd["gatewayAccountId"]);
        Assert.Equal("EUR", (string?)pd["currencyCode"]);
        var en = j["eventNotification"]!;
        Assert.Equal("https://hook.test/webhooks/docusign", (string?)en["url"]);
        Assert.Equal("true", (string?)en["includeHMAC"]);
        var eventi = en["events"]!.AsArray().Select(e => (string?)e).ToList();
        Assert.Contains("envelope-completed", eventi);
        Assert.Contains("envelope-declined", eventi);
    }

    [Fact]
    public async Task CreaBusta_Bonifico_SenzaCampiPagamento()
    {
        var h = new Fake((_, _) => null);
        await Client(h).CreaBusta(Busta(null), CancellationToken.None);
        var tabs = JsonNode.Parse(h.Chiamate[^1].Body!)!["recipients"]!["signers"]![0]!["tabs"]!;
        Assert.NotNull(tabs["signHereTabs"]);
        Assert.Null(tabs["numberTabs"]);
        Assert.Null(tabs["formulaTabs"]);
    }

    [Fact]
    public async Task Token_RiusatoFinoAScadenza()
    {
        var h = new Fake((_, _) => null);
        var c = Client(h);
        await c.CreaBusta(Busta(null), CancellationToken.None);
        await c.CreaBusta(Busta(null), CancellationToken.None);
        Assert.Equal(1, h.Token_);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"errorCode":"ENVELOPE_CANNOT_VOID_INVALID_STATE"}""")]
    [InlineData(HttpStatusCode.NotFound, """{"errorCode":"ENVELOPE_DOES_NOT_EXIST"}""")]
    public async Task Annulla_BustaGiaChiusaOInesistente_BustaNonAnnullabile(HttpStatusCode stato, string corpo)
    {
        var h = new Fake((_, _) => Json(corpo, stato));
        await Assert.ThrowsAsync<BustaNonAnnullabileException>(() => Client(h).Annulla("env-1", "motivo", CancellationToken.None));
    }

    [Fact]
    public async Task Annulla_400ConAltroCodice_DocuSignExceptionNonBustaNonAnnullabile()
    {
        var h = new Fake((_, _) => Json("""{"errorCode":"INVALID_REQUEST_BODY"}""", HttpStatusCode.BadRequest));
        var e = await Assert.ThrowsAnyAsync<DocuSignException>(() => Client(h).Annulla("env-1", "motivo", CancellationToken.None));
        Assert.IsNotType<BustaNonAnnullabileException>(e);
    }

    [Fact]
    public async Task Annulla_MotivoLungo_TroncatoA200()
    {
        var h = new Fake((_, _) => Json("{}"));
        await Client(h).Annulla("env-1", new string('x', 500), CancellationToken.None);
        Assert.Equal(200, ((string?)JsonNode.Parse(h.Chiamate[^1].Body!)!["voidedReason"])!.Length);
    }

    [Fact]
    public async Task CreaBusta_Carta_SenzaStatoInPaymentDetails()
    {
        var h = new Fake((_, _) => null);
        await Client(h).CreaBusta(Busta(10m), CancellationToken.None);
        var pd = JsonNode.Parse(h.Chiamate[^1].Body!)!["recipients"]!["signers"]![0]!["tabs"]!["formulaTabs"]![0]!["paymentDetails"]!;
        Assert.Null(pd["status"]);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "SIGN_AT_DOCUSIGN")]
    public async Task CreaBusta_EmbeddedStartUrl_SoloSeLaMailLaManda_DocuSign(bool emailDaDocuSign, string? atteso)
    {
        var h = new Fake((_, _) => null);
        await Client(h).CreaBusta(Busta(null) with { EmailDaDocuSign = emailDaDocuSign }, CancellationToken.None);
        var s = JsonNode.Parse(h.Chiamate[^1].Body!)!["recipients"]!["signers"]![0]!;
        Assert.Equal(atteso, (string?)s["embeddedRecipientStartURL"]);
    }

    [Fact]
    public async Task RimandaEmail_PutConResendEnvelope()
    {
        var h = new Fake((_, _) => Json("{}"));
        await Client(h).RimandaEmail("env-1", CancellationToken.None);
        var c = h.Chiamate[^1];
        Assert.Equal(HttpMethod.Put, c.Req.Method);
        Assert.EndsWith("/accounts/acc-1/envelopes/env-1", c.Req.RequestUri!.AbsolutePath);
        Assert.Equal("?resend_envelope=true", c.Req.RequestUri.Query);
    }

    [Fact]
    public async Task RimandaEmail_Errore_DocuSignException() =>
        await Assert.ThrowsAnyAsync<DocuSignException>(() => Client(new Fake((_, _) => Json("{}", HttpStatusCode.BadRequest))).RimandaEmail("env-1", CancellationToken.None));

    [Fact]
    public async Task Annulla_Ok_InviaVoided()
    {
        var h = new Fake((_, _) => Json("{}"));
        await Client(h).Annulla("env-1", "Documento annullato.", CancellationToken.None);
        var c = h.Chiamate[^1];
        Assert.Equal(HttpMethod.Put, c.Req.Method);
        Assert.EndsWith("/accounts/acc-1/envelopes/env-1", c.Req.RequestUri!.AbsolutePath);
        Assert.Contains("\"status\":\"voided\"", c.Body);
        Assert.Contains("\"voidedReason\":\"Documento annullato.\"", c.Body);
    }

    [Fact]
    public async Task UrlFirma_ERestituisceUrl()
    {
        var h = new Fake((_, _) => Json("""{"url":"https://demo.docusign.net/firma/xyz"}"""));
        var url = await Client(h).UrlFirma("env-1", Firmatario, "https://sito.test/contrattofirmato", CancellationToken.None);
        Assert.Equal("https://demo.docusign.net/firma/xyz", url);
        var j = JsonNode.Parse(h.Chiamate[^1].Body!)!;
        Assert.Equal(Contatto.ToString(), (string?)j["clientUserId"]);
        Assert.Equal("none", (string?)j["authenticationMethod"]);
        Assert.Equal("https://sito.test/contrattofirmato", (string?)j["returnUrl"]);
    }

    [Fact]
    public async Task ScaricaFirmato_RestituisceIByte()
    {
        var h = new Fake((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([9, 8, 7]) });
        var pdf = await Client(h).ScaricaFirmato("env-1", CancellationToken.None);
        Assert.Equal([9, 8, 7], pdf);
        Assert.EndsWith("/envelopes/env-1/documents/combined", h.Chiamate[^1].Req.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Errore_NonEspongeSegreti()
    {
        var h = new Fake((_, _) => Json($"{{\"message\":\"boom {Token} {ChiavePrivata}\"}}", HttpStatusCode.InternalServerError));
        var ex = await Assert.ThrowsAnyAsync<DocuSignException>(() => Client(h).CreaBusta(Busta(null), CancellationToken.None));
        Assert.DoesNotContain(Token, ex.Message);
        Assert.DoesNotContain("PRIVATE KEY", ex.Message);
        Assert.Contains("500", ex.Message);
    }

    class Tempo(DateTimeOffset ora) : TimeProvider
    {
        public DateTimeOffset Ora = ora;
        public override DateTimeOffset GetUtcNow() => Ora;
    }

    [Fact]
    public async Task Jwt_HaClaimEFirmaAttesi()
    {
        var h = new Fake((_, _) => null);
        await Client(h).CreaBusta(Busta(null), CancellationToken.None);
        var assertion = System.Web.HttpUtility.ParseQueryString(h.Chiamate[0].Body!)["assertion"]!;
        var r = await new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().ValidateTokenAsync(assertion, new Microsoft.IdentityModel.Tokens.TokenValidationParameters
        {
            IssuerSigningKey = new Microsoft.IdentityModel.Tokens.RsaSecurityKey(Rsa.ExportParameters(false)),
            ValidIssuer = "ik", ValidAudience = "account-d.docusign.com", ValidAlgorithms = ["RS256"],
        });
        Assert.True(r.IsValid, r.Exception?.Message);
        var jwt = (Microsoft.IdentityModel.JsonWebTokens.JsonWebToken)r.SecurityToken;
        Assert.Equal("RS256", jwt.Alg);
        Assert.Equal("uid", jwt.GetClaim("sub").Value);
        Assert.Equal("signature impersonation", jwt.GetClaim("scope").Value);
    }

    [Fact]
    public async Task Token_ScadutoDopoMargine_NeRichiedeUnoNuovo()
    {
        var h = new Fake((_, _) => null);
        var t = new Tempo(DateTimeOffset.UtcNow);
        var c = Client(h, t);
        await c.CreaBusta(Busta(null), CancellationToken.None);
        t.Ora = t.Ora.AddSeconds(3600 - 5 * 60 - 1);   // appena prima del margine
        await c.CreaBusta(Busta(null), CancellationToken.None);
        Assert.Equal(1, h.Token_);
        t.Ora = t.Ora.AddSeconds(2);                   // oltre expires_in - 5 minuti
        await c.CreaBusta(Busta(null), CancellationToken.None);
        Assert.Equal(2, h.Token_);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReteAssenteOTimeout_DiventaDocuSignException(bool timeout)
    {
        var h = new Fake((_, _) => throw (timeout ? new TaskCanceledException("t") : new HttpRequestException("rete")));
        var ex = await Assert.ThrowsAnyAsync<DocuSignException>(() => Client(h).CreaBusta(Busta(null), CancellationToken.None));
        Assert.Equal("DocuSign non raggiungibile.", ex.Message);
    }

    [Fact]
    public async Task AnnullamentoDelChiamante_NonEWrappato()
    {
        var h = new Fake((_, _) => null);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(h).CreaBusta(Busta(null), cts.Token));
    }
}
