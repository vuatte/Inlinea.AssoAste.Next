using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

/// <summary>Access token e base URI di DocuSign, condivisi tra le richieste fino a 5 minuti prima della scadenza.</summary>
public class DocuSignTokenCache
{
    internal readonly SemaphoreSlim Lock = new(1, 1);
    internal (string Token, string BaseUri, DateTime Scadenza)? Valore;
}

public class DocuSignClient(HttpClient http, IOptions<DocuSignOptions> opzioni, DocuSignTokenCache cache, TimeProvider? tempo = null) : IDocuSign
{
    readonly DocuSignOptions _o = opzioni.Value;
    readonly TimeProvider _t = tempo ?? TimeProvider.System;
    DateTime Adesso => _t.GetUtcNow().UtcDateTime;

    // Rete assente o timeout (non causato dal chiamante) diventano DocuSignException: i chiamanti catturano solo quella.
    async Task<HttpResponseMessage> Manda(HttpRequestMessage req, CancellationToken ct)
    {
        try { return await http.SendAsync(req, ct); }
        catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new DocuSignException("DocuSign non raggiungibile.");
        }
    }

    public async Task<string> CreaBusta(BustaDaInviare b, CancellationToken ct)
    {
        var tabs = new JsonObject
        {
            ["signHereTabs"] = new JsonArray(new JsonObject { ["anchorString"] = "/f/", ["anchorUnits"] = "pixels", ["anchorXOffset"] = "0", ["anchorYOffset"] = "0" }),
        };
        if (b.Importo is decimal importo)
        {
            tabs["numberTabs"] = new JsonArray(new JsonObject
            {
                ["tabLabel"] = "PaymentAmount", ["name"] = "PaymentAmount", ["anchorString"] = "/p/", ["anchorUnits"] = "pixels",
                ["anchorXOffset"] = "0", ["anchorYOffset"] = "0", ["locked"] = "true", ["font"] = "arial", ["fontColor"] = "white",
                ["value"] = importo.ToString("0.00", CultureInfo.InvariantCulture),
            });
            tabs["formulaTabs"] = new JsonArray(new JsonObject
            {
                ["tabLabel"] = "PaymentFormula", ["formula"] = "[PaymentAmount] * 100", ["roundDecimalPlaces"] = "0",
                // Posizione fissa e nascosto: con anchorString DocuSign scarta paymentDetails senza errore (verificato in demo).
                ["required"] = "true", ["locked"] = "true", ["hidden"] = "true",
                ["documentId"] = "1", ["pageNumber"] = "1", ["xPosition"] = "0", ["yPosition"] = "0",
                ["paymentDetails"] = new JsonObject
                {
                    ["currencyCode"] = "EUR", ["gatewayAccountId"] = _o.StripeGatewayId, ["gatewayName"] = "stripe", ["gatewayDisplayName"] = "Stripe",
                    ["lineItems"] = new JsonArray(new JsonObject { ["name"] = b.NomeDocumento, ["description"] = b.NomeDocumento, ["itemCode"] = b.Ticket, ["amountReference"] = "PaymentAmount" }),
                },
            });
        }

        var firmatario = new JsonObject
        {
            ["recipientId"] = "1", ["routingOrder"] = "1", ["name"] = b.Firmatario.Nome, ["email"] = b.Firmatario.Email,
            ["clientUserId"] = b.Firmatario.ContattoId.ToString(),
            ["tabs"] = tabs,
        };
        // Con embeddedRecipientStartURL DocuSign manda la mail con il suo link; senza, la firma si apre solo dal sito.
        if (b.EmailDaDocuSign) firmatario["embeddedRecipientStartURL"] = "SIGN_AT_DOCUSIGN";
        var corpo = new JsonObject
        {
            ["emailSubject"] = b.Oggetto,
            ["emailBlurb"] = b.Testo,
            ["status"] = "sent",
            ["documents"] = new JsonArray(new JsonObject { ["documentBase64"] = Convert.ToBase64String(b.Pdf), ["name"] = b.NomeDocumento, ["fileExtension"] = "pdf", ["documentId"] = "1" }),
            ["recipients"] = new JsonObject { ["signers"] = new JsonArray(firmatario) },
            ["eventNotification"] = new JsonObject
            {
                ["url"] = _o.UrlWebhook, ["requireAcknowledgment"] = "true", ["includeHMAC"] = "true", ["deliveryMode"] = "SIM",
                ["events"] = new JsonArray("envelope-completed", "envelope-declined"),
                ["eventData"] = new JsonObject { ["version"] = "restv2.1", ["format"] = "json", ["includeData"] = new JsonArray("recipients", "tabs", "payment_tabs") },
            },
        };
        var r = await Invia(HttpMethod.Post, "envelopes", corpo, ct);
        return r?["envelopeId"]?.GetValue<string>() ?? throw new DocuSignException("DocuSign non ha restituito l'identificativo della busta.");
    }

    public Task RimandaEmail(string envelopeId, CancellationToken ct) =>
        Invia(HttpMethod.Put, $"envelopes/{Uri.EscapeDataString(envelopeId)}?resend_envelope=true", new JsonObject(), ct);

    public async Task Annulla(string envelopeId, string motivo, CancellationToken ct)
    {
        // DocuSign accetta al massimo 200 caratteri in voidedReason.
        var ragione = motivo.Length > 200 ? motivo[..200] : motivo;
        try { await Invia(HttpMethod.Put, $"envelopes/{Uri.EscapeDataString(envelopeId)}", new JsonObject { ["status"] = "voided", ["voidedReason"] = ragione }, ct); }
        catch (DocuSignHttpException e) when (e.Stato == HttpStatusCode.NotFound || e.Codice is "ENVELOPE_CANNOT_VOID_INVALID_STATE" or "ENVELOPE_DOES_NOT_EXIST")
        {
            throw new BustaNonAnnullabileException("La busta DocuSign non esiste, e' gia' annullata o gia' chiusa.");
        }
    }

    public async Task<string> UrlFirma(string envelopeId, FirmatarioBusta f, string returnUrl, CancellationToken ct)
    {
        var r = await Invia(HttpMethod.Post, $"envelopes/{Uri.EscapeDataString(envelopeId)}/views/recipient", new JsonObject
        {
            ["returnUrl"] = returnUrl, ["authenticationMethod"] = "none", ["recipientId"] = "1",
            ["clientUserId"] = f.ContattoId.ToString(), ["userName"] = f.Nome, ["email"] = f.Email,
        }, ct);
        return r?["url"]?.GetValue<string>() ?? throw new DocuSignException("DocuSign non ha restituito l'indirizzo di firma.");
    }

    public async Task<byte[]> ScaricaFirmato(string envelopeId, CancellationToken ct)
    {
        var (token, baseUri) = await Accesso(ct);
        using var req = Richiesta(HttpMethod.Get, token, $"{baseUri}/restapi/v2.1/accounts/{_o.AccountId}/envelopes/{Uri.EscapeDataString(envelopeId)}/documents/combined");
        using var res = await Manda(req, ct);
        if (!res.IsSuccessStatusCode) throw Errore(res.StatusCode, await res.Content.ReadAsStringAsync(ct));
        return await res.Content.ReadAsByteArrayAsync(ct);
    }

    // --- HTTP ---

    // I codici errore di "busta già chiusa o inesistente" (usati da Annulla) sono da confermare in demo; ogni altro 400 blocca.
    class DocuSignHttpException(HttpStatusCode stato, string? codice, string message) : DocuSignException(message)
    {
        public HttpStatusCode Stato { get; } = stato;
        public string? Codice { get; } = codice;
    }

    static HttpRequestMessage Richiesta(HttpMethod m, string token, string url)
    {
        var req = new HttpRequestMessage(m, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }

    // Il messaggio contiene solo stato HTTP e codice errore di DocuSign: mai il corpo grezzo, token o chiavi.
    static DocuSignHttpException Errore(HttpStatusCode stato, string corpo)
    {
        string? codice = null;
        try { codice = JsonNode.Parse(corpo)?["errorCode"]?.GetValue<string>(); } catch (Exception) { }
        return new(stato, codice, $"DocuSign ha risposto {(int)stato}{(codice == null ? "" : " (" + codice + ")")}.");
    }

    async Task<JsonNode?> Invia(HttpMethod m, string percorso, JsonNode corpo, CancellationToken ct)
    {
        var (token, baseUri) = await Accesso(ct);
        using var req = Richiesta(m, token, $"{baseUri}/restapi/v2.1/accounts/{_o.AccountId}/{percorso}");
        req.Content = JsonContent.Create(corpo);
        using var res = await Manda(req, ct);
        var testo = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode) throw Errore(res.StatusCode, testo);
        return string.IsNullOrWhiteSpace(testo) ? null : JsonNode.Parse(testo);
    }

    // --- Autenticazione JWT grant ---

    async Task<(string Token, string BaseUri)> Accesso(CancellationToken ct)
    {
        await cache.Lock.WaitAsync(ct);
        try
        {
            if (cache.Valore is { } v && v.Scadenza > Adesso) return (v.Token, v.BaseUri);

            var auth = $"https://{_o.AuthServer}";
            using var rt = new HttpRequestMessage(HttpMethod.Post, $"{auth}/oauth/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = CreaJwt(),
                }),
            };
            using var tr = await Manda(rt, ct);
            var tj = await tr.Content.ReadAsStringAsync(ct);
            if (!tr.IsSuccessStatusCode) throw new DocuSignException($"Autenticazione DocuSign rifiutata ({(int)tr.StatusCode}).");
            var tn = JsonNode.Parse(tj);
            var token = tn?["access_token"]?.GetValue<string>() ?? throw new DocuSignException("Autenticazione DocuSign: token mancante.");
            var scade = tn?["expires_in"]?.GetValue<int>() ?? 3600;

            using var ru = Richiesta(HttpMethod.Get, token, $"{auth}/oauth/userinfo");
            using var ur = await Manda(ru, ct);
            if (!ur.IsSuccessStatusCode) throw new DocuSignException($"DocuSign: lettura dell'account non riuscita ({(int)ur.StatusCode}).");
            var conti = JsonNode.Parse(await ur.Content.ReadAsStringAsync(ct))?["accounts"]?.AsArray();
            var baseUri = conti?.FirstOrDefault(a => string.Equals(a?["account_id"]?.GetValue<string>(), _o.AccountId, StringComparison.OrdinalIgnoreCase))?["base_uri"]?.GetValue<string>()
                ?? throw new DocuSignException("DocuSign: l'account configurato non risulta tra quelli dell'utente.");

            baseUri = baseUri.TrimEnd('/');
            cache.Valore = (token, baseUri, Adesso.AddSeconds(scade).AddMinutes(-5));
            return (token, baseUri);
        }
        finally { cache.Lock.Release(); }
    }

    string CreaJwt()
    {
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(_o.PrivateKey);
            var d = new SecurityTokenDescriptor
            {
                Issuer = _o.IntegrationKey,
                Audience = _o.AuthServer,
                Expires = Adesso.AddHours(1),
                Subject = new ClaimsIdentity([new Claim("sub", _o.UserId), new Claim("scope", _o.Scope)]),
                // La chiave RSA e' locale e usa-e-getta: niente cache dei signature provider.
                SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa) { CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256),
            };
            return new JsonWebTokenHandler().CreateToken(d);
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException)
        {
            throw new DocuSignException("Chiave privata DocuSign non valida o non configurata.");
        }
    }
}
