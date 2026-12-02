using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Inlinea.AssoAste.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Inlinea.AssoAste.Web.Tests;

public class ListaTicketTests : IDisposable
{
    readonly SitoFactory _sito = new();
    readonly AccountFinto _account = new();
    readonly HttpClient _client;

    static readonly Guid Respinta = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    static readonly Guid Inviata = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");

    public ListaTicketTests()
    {
        _sito.Servizi = s =>
        {
            s.RemoveAll<IAccountSito>();
            s.RemoveAll<IRecaptcha>();
            s.AddSingleton<IAccountSito>(_account);
            s.AddSingleton<IRecaptcha>(new RecaptchaFinto());
        };
        _client = _sito.Client();
        _account.ElencoPratiche.AddRange(
        [
            new(Respinta, "CAS-00650-AAA", new DateTime(2026, 11, 20, 9, 30, 0, DateTimeKind.Utc), ["Analisi del fascicolo", "Bollo"], "Acquirente",
                "In attesa di attivazione", false, "Firmato", "Bonifico", "ContabileRespinta", "Importo non corretto", true, true, false),
            new(Inviata, "CAS-00651-BBB", new DateTime(2026, 11, 21, 9, 30, 0, DateTimeKind.Utc), ["Consulenza"], null,
                "In attesa di attivazione", false, "Inviato", "Carta", "DaPagare", null, false, false, true),
        ]);
    }

    public void Dispose() => _sito.Dispose();

    async Task Entra()
    {
        var html = await _client.GetStringAsync("/Account/Accedi?token=tokenvalido");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var r = await _client.PostAsync("/Account/Accedi", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["Token"] = "tokenvalido" }));
        Assert.Equal("/ListaTicket", r.Headers.Location!.OriginalString);
    }

    async Task<string> TokenPagina()
    {
        var html = await _client.GetStringAsync("/ListaTicket");
        return Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    async Task<HttpResponseMessage> Carica(Guid pratica, string? nomeFile, string? token)
    {
        var form = new MultipartFormDataContent { { new StringContent(pratica.ToString()), "incidentId" } };
        if (token is not null) form.Add(new StringContent(token), "__RequestVerificationToken");
        if (nomeFile is not null)
        {
            var f = new ByteArrayContent("%PDF"u8.ToArray());
            f.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(f, "file", nomeFile);
        }
        return await _client.PostAsync("/ListaTicket/UploadContabile", form);
    }

    static async Task<string> Testo(HttpResponseMessage r) => WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());

    [Fact]
    public async Task SenzaLogin_RedirectLogin()
    {
        var r = await _client.GetAsync("/ListaTicket");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("https://localhost/Account/Login", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task MostraPraticheEBadge()
    {
        await Entra();
        var r = await _client.GetAsync("/ListaTicket");
        var html = await Testo(r);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("CAS-00650-AAA", html);
        Assert.Contains("Analisi del fascicolo", html);
        Assert.Contains("Contabile respinta", html);
        Assert.Contains("Importo non corretto", html);
        Assert.Contains("In attesa di firma", html);
        Assert.Contains($"DownloadContratto?incidentId={Respinta}", html);
        Assert.DoesNotContain($"DownloadContratto?incidentId={Inviata}", html);
        Assert.Single(Regex.Matches(html, "action=\"/ListaTicket/UploadContabile\""));
        Assert.Contains($"value=\"{Respinta}\"", html);
    }

    [Fact]
    public async Task SenzaContrattoFirmato_NessunoStatoDiPagamento()
    {
        _account.ElencoPratiche.Clear();
        _account.ElencoPratiche.Add(new(Guid.NewGuid(), "CAS-00010-CCC", DateTime.UtcNow, ["Analisi"], null,
            "Completata", true, null, null, "DaPagare", null, false, false, false));
        await Entra();
        var html = await Testo(await _client.GetAsync("/ListaTicket"));
        Assert.Contains("CAS-00010-CCC", html);
        Assert.DoesNotContain("Da pagare", html);
    }

    [Fact]
    public async Task NessunaPratica_Messaggio()
    {
        _account.ElencoPratiche.Clear();
        await Entra();
        Assert.Contains("Nessuna pratica trovata.", await Testo(await _client.GetAsync("/ListaTicket")));
    }

    [Fact]
    public async Task BackendGiu_Messaggio_Non500()
    {
        await Entra();
        _account.Giu = true;
        var r = await _client.GetAsync("/ListaTicket");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Servizio momentaneamente non disponibile", await Testo(r));
    }

    [Fact]
    public async Task Download_PraticaAltrui_404()
    {
        await Entra();
        var r = await _client.GetAsync($"/ListaTicket/DownloadContratto?incidentId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Download_Ok_Pdf()
    {
        _account.Contratti[Respinta] = new FileScaricato("%PDF"u8.ToArray(), "application/pdf", "Modulo Ordine CAS-00650-AAA.pdf");
        await Entra();
        var r = await _client.GetAsync($"/ListaTicket/DownloadContratto?incidentId={Respinta}");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("application/pdf", r.Content.Headers.ContentType!.MediaType);
        Assert.Equal("Modulo Ordine CAS-00650-AAA.pdf", r.Content.Headers.ContentDisposition!.FileNameStar ?? r.Content.Headers.ContentDisposition.FileName);
    }

    [Fact]
    public async Task Upload_Ok_RedirectConMessaggio()
    {
        await Entra();
        var r = await Carica(Respinta, "contabile.pdf", await TokenPagina());
        Assert.Equal("/ListaTicket", r.Headers.Location!.OriginalString);
        var c = Assert.Single(_account.Contabili);
        Assert.Equal((5, Respinta, "contabile.pdf"), (c.Utente, c.Pratica, c.NomeFile));
        Assert.Contains("Contabile caricata: la verificheremo a breve.", await Testo(await _client.GetAsync("/ListaTicket")));
    }

    [Fact]
    public async Task Upload_RegolaViolata_MostraMessaggioBackend()
    {
        await Entra();
        _account.Rifiuto = new AccountNonValidoException("Formato non supportato: usare PDF, JPG o PNG.");
        await Carica(Respinta, "virus.exe", await TokenPagina());
        Assert.Contains("Formato non supportato: usare PDF, JPG o PNG.", await Testo(await _client.GetAsync("/ListaTicket")));
    }

    [Fact]
    public async Task Upload_SenzaFile_Messaggio()
    {
        await Entra();
        await Carica(Respinta, null, await TokenPagina());
        Assert.Empty(_account.Contabili);
        Assert.Contains("Nessun file selezionato.", await Testo(await _client.GetAsync("/ListaTicket")));
    }

    [Fact]
    public async Task Upload_SenzaAntiforgery_Messaggio_NessunaChiamata()
    {
        await Entra();
        var r = await Carica(Respinta, "contabile.pdf", null);
        Assert.Equal("/ListaTicket", r.Headers.Location!.OriginalString);
        Assert.Empty(_account.Contabili);
        Assert.Contains("La sessione è scaduta", await Testo(await _client.GetAsync("/ListaTicket")));
    }

    async Task<HttpResponseMessage> Firma(Guid pratica, string? token)
    {
        var campi = new Dictionary<string, string> { ["incidentId"] = pratica.ToString() };
        if (token is not null) campi["__RequestVerificationToken"] = token;
        return await _client.PostAsync("/ListaTicket/Firma", new FormUrlEncodedContent(campi));
    }

    [Fact]
    public async Task Firma_RedirectAllUrlDocuSign()
    {
        await Entra();
        var r = await Firma(Inviata, await TokenPagina());
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("https://demo.docusign.net/firma/xyz", r.Headers.Location!.OriginalString);
        Assert.Equal((5, Inviata), Assert.Single(_account.Firme));
    }

    [Fact]
    public async Task Firma_PraticaNonTrovata_TornaAllElencoConErrore()
    {
        await Entra();
        var r = await Firma(Guid.NewGuid(), await TokenPagina());
        Assert.Equal("/ListaTicket", r.Headers.Location!.OriginalString);
        Assert.Contains("Pratica non trovata.", await Testo(await _client.GetAsync("/ListaTicket")));
    }

    [Fact]
    public async Task Firma_SenzaAntiforgery_NessunaChiamata()
    {
        await Entra();
        var r = await Firma(Inviata, null);
        Assert.Equal("/ListaTicket", r.Headers.Location!.OriginalString);
        Assert.Empty(_account.Firme);
    }

    [Fact]
    public async Task Firma_BackendGiu_MessaggioGenerico()
    {
        await Entra();
        var token = await TokenPagina();
        _account.Giu = true;
        var r = await Firma(Inviata, token);
        Assert.Equal("/ListaTicket", r.Headers.Location!.OriginalString);
        _account.Giu = false;
        Assert.Contains("Servizio momentaneamente non disponibile", await Testo(await _client.GetAsync("/ListaTicket")));
    }

    [Fact]
    public async Task Index_PraticaFirmabile_MostraPulsanteFirma()
    {
        await Entra();
        var html = await Testo(await _client.GetAsync("/ListaTicket"));
        Assert.Single(Regex.Matches(html, "action=\"/ListaTicket/Firma\""));
        Assert.Contains("Firma contratto", html);
        Assert.Contains($"value=\"{Inviata}\"", html);
    }
}
