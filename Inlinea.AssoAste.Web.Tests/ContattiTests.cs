using System.Net;
using System.Text.RegularExpressions;
using Inlinea.AssoAste.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Inlinea.AssoAste.Web.Tests;

public class ContattiTests : IDisposable
{
    sealed class BackendFinto : IBackendSito
    {
        public Guid? Esistente { get; set; }
        public bool Giu { get; set; }
        public bool EmailGiu { get; set; }
        public List<NuovoContatto> Contatti { get; } = [];
        public List<NuovaRichiesta> Richieste { get; } = [];
        public List<(string Codice, IReadOnlyDictionary<string, string?> Valori, Guid? IncidentId)> Email { get; } = [];
        public readonly Guid NuovoId = Guid.NewGuid(), RichiestaId = Guid.NewGuid();

        void Controlla() { if (Giu) throw new BackendSitoException("Backend non disponibile (503)."); }
        public Task<Guid?> CercaContattoPerEmail(string email, CancellationToken ct) { Controlla(); return Task.FromResult(Esistente); }
        public Task<Guid> CreaContatto(NuovoContatto c, CancellationToken ct) { Controlla(); Contatti.Add(c); return Task.FromResult(NuovoId); }
        public Task<Guid> CreaRichiesta(NuovaRichiesta r, CancellationToken ct) { Controlla(); Richieste.Add(r); return Task.FromResult(RichiestaId); }
        public Task InviaEmail(string codice, IReadOnlyDictionary<string, string?> valori, Guid? incidentId, CancellationToken ct)
        {
            if (EmailGiu) throw new BackendSitoException("Email non inviata.");
            Email.Add((codice, valori, incidentId));
            return Task.CompletedTask;
        }
    }

    sealed class RecaptchaFinto : IRecaptcha
    {
        public bool Esito { get; set; } = true;
        public Task<bool> Valido(string? token, string azione, string? ip, CancellationToken ct) => Task.FromResult(Esito);
    }

    readonly SitoFactory _sito = new();
    readonly BackendFinto _backend = new();
    readonly RecaptchaFinto _recaptcha = new();
    readonly HttpClient _client;

    public ContattiTests()
    {
        _sito.Servizi = s =>
        {
            s.RemoveAll<IBackendSito>();
            s.RemoveAll<IRecaptcha>();
            s.AddSingleton<IBackendSito>(_backend);
            s.AddSingleton<IRecaptcha>(_recaptcha);
        };
        _client = _sito.Client();
    }

    public void Dispose() => _sito.Dispose();

    async Task<HttpResponseMessage> Invia(bool privacy = true)
    {
        var form = await _client.GetStringAsync("/contatti");
        var token = Regex.Match(form, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var campi = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["tipoUtente"] = "3", ["ruolo"] = "2", ["nome"] = "Mario", ["cognome"] = "Rossi",
            ["email"] = "mario@example.com", ["telefono"] = "3331234567", ["messaggio"] = "Vorrei informazioni", ["g-recaptcha-response"] = "t",
        };
        if (privacy) campi["privacy"] = "true";
        return await _client.PostAsync("/contatti/send", new FormUrlEncodedContent(campi));
    }

    [Fact]
    public async Task Contatti_Risponde200()
    {
        var r = await _client.GetAsync("/contatti");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Contatta Asso Aste – Consulenza e assistenza", WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Send_ContattoNuovo_CreaContattoRichiestaEdEmail()
    {
        var r = await Invia();
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/contatti/conferma", r.Headers.Location!.OriginalString);

        var c = Assert.Single(_backend.Contatti);
        Assert.Equal(new NuovoContatto("Mario", "Rossi", "mario@example.com", "3331234567"), c);
        var rich = Assert.Single(_backend.Richieste);
        Assert.Equal(_backend.NuovoId, rich.ContattoId);
        Assert.Equal("Richiesta informazioni", rich.Titolo);
        Assert.Equal("Tipo utente: Privato\nRuolo: Acquirente\nMessaggio: Vorrei informazioni", rich.Descrizione.Replace("\r\n", "\n"));
        Assert.Equal((3, 100001), (rich.OrigineCaso, rich.TipoCaso));

        var (codice, valori, incidentId) = Assert.Single(_backend.Email);
        Assert.Equal("contatti-staff", codice);
        Assert.Equal(_backend.RichiestaId, incidentId);
        Assert.Equal("mario@example.com", valori["Utente.Email"]);
        Assert.Equal("Mario", valori["Utente.Nome"]);
        Assert.Equal("Rossi", valori["Utente.Cognome"]);
        Assert.Equal("Vorrei informazioni", valori["Utente.Messaggio"]);
        Assert.Equal("Privato", valori["Utente.TipoUtente"]);
        Assert.Equal("Si", valori["Utente.ConsensoPrivacy"]);
    }

    [Fact]
    public async Task Send_EmailEsistente_NonModificaIlContatto()
    {
        _backend.Esistente = Guid.NewGuid();
        await Invia();
        Assert.Empty(_backend.Contatti);
        Assert.Equal(_backend.Esistente, Assert.Single(_backend.Richieste).ContattoId);
    }

    [Fact]
    public async Task Send_PrivacyNonSpuntata_RestaSulForm()
    {
        var r = await Invia(privacy: false);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Empty(_backend.Richieste);
        Assert.Empty(_backend.Email);
    }

    [Fact]
    public async Task Send_RecaptchaNonValido_MostraErrore()
    {
        _recaptcha.Esito = false;
        var r = await Invia();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Verifica anti-spam non superata. Riprova.", WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
        Assert.Empty(_backend.Richieste);
    }

    [Fact]
    public async Task Send_BackendGiu_EmailOk_Conferma()
    {
        _backend.Giu = true;
        var r = await Invia();
        Assert.Equal("/contatti/conferma", r.Headers.Location!.OriginalString);
        var (_, _, incidentId) = Assert.Single(_backend.Email);
        Assert.Null(incidentId);
        var conferma = await _client.GetStringAsync("/contatti/conferma");
        Assert.DoesNotContain("Errore nell", conferma);
    }

    [Fact]
    public async Task Send_TuttoGiu_ConfermaConTitoloErrore()
    {
        _backend.Giu = true;
        _backend.EmailGiu = true;
        var r = await Invia();
        Assert.Equal("/contatti/conferma", r.Headers.Location!.OriginalString);
        Assert.Contains("Errore nell&#x27;invio dell&#x27;Email", await _client.GetStringAsync("/contatti/conferma"));
    }

    [Fact]
    public async Task Send_BackendRealeSpento_ConfermaConTitoloErrore_NonErrore500()
    {
        // BackendSito vero puntato a una porta chiusa: errori di rete, non BackendSitoException "simulate"
        using var sito = new SitoFactory();
        sito.Servizi = s =>
        {
            s.RemoveAll<IRecaptcha>();
            s.AddSingleton<IRecaptcha>(_recaptcha);
            s.Configure<BackendOptions>(o => { o.BaseUrl = "http://127.0.0.1:9/api/"; o.Token = "t"; });
        };
        var client = sito.Client();
        var form = await client.GetStringAsync("/contatti");
        var token = Regex.Match(form, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var r = await client.PostAsync("/contatti/send", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["tipoUtente"] = "3", ["ruolo"] = "2", ["nome"] = "Mario", ["cognome"] = "Rossi",
            ["email"] = "mario@example.com", ["telefono"] = "333", ["messaggio"] = "Ciao", ["privacy"] = "true",
        }));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/contatti/conferma", r.Headers.Location!.OriginalString);
        Assert.Contains("Errore nell&#x27;invio dell&#x27;Email", await client.GetStringAsync("/contatti/conferma"));
    }

    [Fact]
    public async Task Send_AntiforgeryNonValido_TornaAlFormConAvviso()
    {
        var r = await _client.PostAsync("/contatti/send", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["tipoUtente"] = "3", ["ruolo"] = "2", ["nome"] = "Mario", ["cognome"] = "Rossi",
            ["email"] = "mario@example.com", ["telefono"] = "333", ["messaggio"] = "Messaggio da non perdere", ["privacy"] = "true",
        }));
        var html = WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("La sessione è scaduta", html);
        Assert.Contains("Messaggio da non perdere", html);
        Assert.Empty(_backend.Richieste);
    }

    [Fact]
    public async Task Conferma_200()
    {
        var r = await _client.GetAsync("/contatti/conferma");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }
}
