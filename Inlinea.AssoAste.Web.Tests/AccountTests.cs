using System.Net;
using System.Text.RegularExpressions;
using Inlinea.AssoAste.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Inlinea.AssoAste.Web.Tests;

public class AccountTests : IDisposable
{
    static readonly Guid Stamp = Guid.Parse("22222222-2222-2222-2222-222222222222");
    static readonly UtenteSito Ada = new(5, "Ada", "Rossi", "ada@example.com", Stamp);

    sealed class AccountFinto : IAccountSito
    {
        public UtenteSito? EsitoLogin { get; set; }
        public UtenteSito? EsitoToken { get; set; } = Ada;
        public ProfiloSito? EsitoProfilo { get; set; }
        public bool PasswordAttualeGiusta { get; set; } = true;
        public bool Giu { get; set; }
        public AccountNonValidoException? Rifiuto { get; set; }
        public List<string> MagicLink { get; } = [];
        public List<string> Reset { get; } = [];
        public List<DatiRegistrazione> Registrazioni { get; } = [];
        public List<(string Token, string Scopo, string? NuovaPassword)> Consumi { get; } = [];
        public List<DatiProfilo> Aggiornamenti { get; } = [];
        public List<(string Attuale, string Nuova)> CambiPassword { get; } = [];
        public List<ConsensoSito> Tipi { get; } =
        [
            new(1, "Privacy", true, false, false), new(2, "Newsletter", false, true, false),
            new(3, "Società del gruppo", false, false, false), new(16, "Termini", true, false, false),
        ];

        void Controlla() { if (Giu) throw new BackendSitoException("Backend non disponibile (503)."); }
        public Task<UtenteSito?> Login(string email, string password, CancellationToken ct) { Controlla(); return Task.FromResult(EsitoLogin); }
        public Task RichiediMagicLink(string email, CancellationToken ct) { Controlla(); MagicLink.Add(email); return Task.CompletedTask; }
        public Task Registra(DatiRegistrazione d, CancellationToken ct)
        {
            Controlla();
            if (Rifiuto is not null) throw Rifiuto;
            Registrazioni.Add(d);
            return Task.CompletedTask;
        }
        public Task RichiediReset(string email, CancellationToken ct) { Controlla(); Reset.Add(email); return Task.CompletedTask; }
        public Task<UtenteSito?> ConsumaToken(string token, string scopo, string? nuovaPassword, CancellationToken ct)
        {
            Controlla();
            Consumi.Add((token, scopo, nuovaPassword));
            return Task.FromResult(EsitoToken);
        }
        public Task<ProfiloSito?> Profilo(int id, CancellationToken ct) { Controlla(); return Task.FromResult(EsitoProfilo); }
        public Task AggiornaProfilo(int id, DatiProfilo d, CancellationToken ct) { Controlla(); Aggiornamenti.Add(d); return Task.CompletedTask; }
        public Task<bool> CambiaPassword(int id, string attuale, string nuova, CancellationToken ct)
        {
            Controlla();
            CambiPassword.Add((attuale, nuova));
            return Task.FromResult(PasswordAttualeGiusta);
        }
        public Task<IReadOnlyList<ConsensoSito>> Consensi(CancellationToken ct) { Controlla(); return Task.FromResult<IReadOnlyList<ConsensoSito>>(Tipi); }
    }

    sealed class RecaptchaFinto : IRecaptcha
    {
        public bool Esito { get; set; } = true;
        public Task<bool> Valido(string? token, string azione, string? ip, CancellationToken ct) => Task.FromResult(Esito);
    }

    readonly SitoFactory _sito = new();
    readonly AccountFinto _account = new();
    readonly RecaptchaFinto _recaptcha = new();
    readonly HttpClient _client;

    public AccountTests()
    {
        _sito.Servizi = s =>
        {
            s.RemoveAll<IAccountSito>();
            s.RemoveAll<IRecaptcha>();
            s.AddSingleton<IAccountSito>(_account);
            s.AddSingleton<IRecaptcha>(_recaptcha);
        };
        _client = _sito.Client();
    }

    public void Dispose() => _sito.Dispose();

    async Task<string> TokenDa(string url)
    {
        var html = await _client.GetStringAsync(url);
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        Assert.True(m.Success, $"nessun token antiforgery in {url}");
        return m.Groups[1].Value;
    }

    /// <summary>POST con il token antiforgery preso dalla pagina indicata (null = senza token).</summary>
    async Task<HttpResponseMessage> Invia(string url, Dictionary<string, string> campi, string? paginaToken)
    {
        if (paginaToken is not null) campi["__RequestVerificationToken"] = await TokenDa(paginaToken);
        return await _client.PostAsync(url, new FormUrlEncodedContent(campi));
    }

    static async Task<string> Testo(HttpResponseMessage r) => WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());

    static bool ImpostaCookieSessione(HttpResponseMessage r) =>
        r.Headers.TryGetValues("Set-Cookie", out var c) && c.Any(h => h.StartsWith(".AspNetCore.Cookies=") && !h.StartsWith(".AspNetCore.Cookies=;"));

    async Task EntraComeAda()
    {
        var r = await Invia("/Account/Accedi", new() { ["Token"] = "tokenvalido" }, "/Account/Accedi?token=tokenvalido");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        _account.Consumi.Clear();
    }

    static ProfiloSito ProfiloAda(Guid stamp) => new(5, "Ada", "Rossi", "ada@example.com", "3331234567", null,
        [new(1, "Privacy", true, false, true), new(2, "Newsletter", false, true, false), new(3, "Gruppo", false, false, false), new(16, "Termini", true, false, true)],
        stamp, true);

    // ---- Login ----

    [Fact]
    public async Task Login_Ok_ImpostaCookieERedirectReturnUrlLocale()
    {
        _account.EsitoLogin = Ada;
        var r = await Invia("/Account/Login", new() { ["Email"] = "ada@example.com", ["Password"] = "Password2024", ["ReturnUrl"] = "/contatti" }, "/Account/Login");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/contatti", r.Headers.Location!.OriginalString);
        Assert.True(ImpostaCookieSessione(r));
    }

    [Theory]
    [InlineData("https://malevolo.example/x")]
    [InlineData("//malevolo.example/x")]
    public async Task Login_ReturnUrlEsterno_RedirectHome(string returnUrl)
    {
        _account.EsitoLogin = Ada;
        var r = await Invia("/Account/Login", new() { ["Email"] = "ada@example.com", ["Password"] = "Password2024", ["ReturnUrl"] = returnUrl }, "/Account/Login");
        Assert.Equal("/", r.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Login_Errato_MessaggioGenerico()
    {
        var r = await Invia("/Account/Login", new() { ["Email"] = "ada@example.com", ["Password"] = "sbagliata1" }, "/Account/Login");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Email o password non corretti.", await Testo(r));
        Assert.False(ImpostaCookieSessione(r));
    }

    [Fact]
    public async Task Login_BackendGiu_MessaggioServizioNonDisponibile()
    {
        _account.Giu = true;
        var r = await Invia("/Account/Login", new() { ["Email"] = "ada@example.com", ["Password"] = "Password2024" }, "/Account/Login");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Servizio momentaneamente non disponibile", await Testo(r));
    }

    [Fact]
    public async Task Login_SestaRichiestaInUnMinuto_429()
    {
        var campi = new Dictionary<string, string> { ["Email"] = "ada@example.com", ["Password"] = "x" };
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync("/Account/Login", new FormUrlEncodedContent(campi))).StatusCode);
        var r = await _client.PostAsync("/Account/Login", new FormUrlEncodedContent(campi));
        Assert.Equal(HttpStatusCode.TooManyRequests, r.StatusCode);
        Assert.Contains("Troppi tentativi", await Testo(r));
    }

    [Fact]
    public async Task Login_VecchioLinkConToken_LinkNonValido()
    {
        var r = await _client.GetAsync("/Account/Login?token=eyJhbGciOi.eyJzdWIi.firma");
        Assert.Contains("Link non valido o scaduto", await Testo(r));
    }

    // ---- POST senza antiforgery: form con avviso, mai 500 ----

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/MagicLink")]
    [InlineData("/Account/Accedi")]
    [InlineData("/Account/Registrazione")]
    [InlineData("/Account/ConfermaRegistrazione")]
    [InlineData("/Account/RecoverPassword")]
    [InlineData("/Account/ResetPassword")]
    public async Task Post_SenzaAntiforgery_FormConAvviso(string url)
    {
        var r = await Invia(url, new() { ["Email"] = "ada@example.com", ["Token"] = "tokenvalido" }, null);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("La sessione è scaduta", await Testo(r));
        Assert.Empty(_account.Consumi);
        Assert.Empty(_account.MagicLink);
    }

    // ---- Magic link ----

    [Fact]
    public async Task MagicLink_RispostaUguale_ConOSenzaUtente()
    {
        var r1 = await Invia("/Account/MagicLink", new() { ["Email"] = "ada@example.com" }, "/Account/MagicLink");
        var r2 = await Invia("/Account/MagicLink", new() { ["Email"] = "nessuno@example.com" }, "/Account/MagicLink");
        var (t1, t2) = (await Testo(r1), await Testo(r2));
        Assert.Contains("Controlla la tua email", t1);
        Assert.Equal(t1, t2);
        Assert.Equal(["ada@example.com", "nessuno@example.com"], _account.MagicLink);
    }

    [Fact]
    public async Task MagicLink_RecaptchaNonValido_NonInvia()
    {
        _recaptcha.Esito = false;
        var r = await Invia("/Account/MagicLink", new() { ["Email"] = "ada@example.com" }, "/Account/MagicLink");
        Assert.Contains("Verifica anti-spam non superata", await Testo(r));
        Assert.Empty(_account.MagicLink);
    }

    [Fact]
    public async Task Accedi_Get_NonConsumaIlToken()
    {
        var r = await _client.GetAsync("/Account/Accedi?token=tokenvalido");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("value=\"tokenvalido\"", await r.Content.ReadAsStringAsync());
        Assert.Empty(_account.Consumi);
    }

    [Fact]
    public async Task Accedi_Post_TokenValido_Login()
    {
        var r = await Invia("/Account/Accedi", new() { ["Token"] = "tokenvalido" }, "/Account/Accedi?token=tokenvalido");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/Account/Profilo", r.Headers.Location!.OriginalString);
        Assert.True(ImpostaCookieSessione(r));
        Assert.Equal([("tokenvalido", "MagicLink", (string?)null)], _account.Consumi);
    }

    [Fact]
    public async Task Accedi_Post_TokenRifiutato_LinkNonValido()
    {
        _account.EsitoToken = null;
        var r = await Invia("/Account/Accedi", new() { ["Token"] = "tokenusato" }, "/Account/Accedi?token=tokenusato");
        Assert.Contains("Link non valido o scaduto", await Testo(r));
        Assert.False(ImpostaCookieSessione(r));
    }

    [Theory]
    [InlineData("/Account/Accedi?token=eyJhbGciOi.eyJzdWIi.firma")]
    [InlineData("/Account/Accedi")]
    [InlineData("/Account/ConfermaRegistrazione?token=eyJhbGciOi.eyJzdWIi.firma")]
    [InlineData("/Account/ResetPassword?token=eyJhbGciOi.eyJzdWIi.firma")]
    public async Task Accedi_TokenLegacyJwt_LinkNonValido(string url)
    {
        var r = await _client.GetAsync(url);
        Assert.Contains("Link non valido o scaduto", await Testo(r));
        Assert.Empty(_account.Consumi);
    }

    // ---- Registrazione e attivazione ----

    static Dictionary<string, string> DatiRegistrazione(string password = "Password2024") => new()
    {
        ["Nome"] = "Ada", ["Cognome"] = "Rossi", ["Email"] = "ada@example.com", ["Telefono"] = "3331234567",
        ["Password"] = password, ["ConfirmPassword"] = password, ["ConsensoPrivacy"] = "true", ["PrivacySocietaGruppo"] = "true", ["ConsensoTermini"] = "true",
    };

    [Fact]
    public async Task Registrazione_EmailInviata_ConsensiComeIlLegacy()
    {
        var r = await Invia("/Account/Registrazione", DatiRegistrazione(), "/Account/Registrazione");
        Assert.Contains("Controlla la tua email", await Testo(r));
        var d = Assert.Single(_account.Registrazioni);
        Assert.Equal("ada@example.com", d.Email);
        Assert.Equal(new Dictionary<int, bool> { [1] = true, [2] = false, [3] = true, [16] = true }, d.Consensi);
    }

    [Fact]
    public async Task Registrazione_PasswordDebole_RestaSulForm()
    {
        var r = await Invia("/Account/Registrazione", DatiRegistrazione("corta1"), "/Account/Registrazione");
        Assert.Contains("almeno 10 caratteri", await Testo(r));
        Assert.Empty(_account.Registrazioni);
    }

    [Fact]
    public async Task Registrazione_SenzaTermini_RestaSulForm()
    {
        var dati = DatiRegistrazione();
        dati.Remove("ConsensoTermini");
        var r = await Invia("/Account/Registrazione", dati, "/Account/Registrazione");
        Assert.Contains("termini e le condizioni", await Testo(r));
        Assert.Empty(_account.Registrazioni);
    }

    [Fact]
    public async Task Registrazione_RifiutataDalBackend_MostraMessaggio()
    {
        _account.Rifiuto = new AccountNonValidoException("Devi accettare i consensi obbligatori.");
        var r = await Invia("/Account/Registrazione", DatiRegistrazione(), "/Account/Registrazione");
        Assert.Contains("Devi accettare i consensi obbligatori.", await Testo(r));
    }

    [Theory]
    [InlineData("/Account/ConfermaRegistrazione?token=tokenvalido")]
    [InlineData("/Account/ActivateAccount?token=tokenvalido")]
    public async Task Attivazione_GetMostraPulsante_PostConsuma(string url)
    {
        var r = await Invia("/Account/ConfermaRegistrazione", new() { ["Token"] = "tokenvalido" }, url);
        Assert.Equal("/Account/Profilo", r.Headers.Location!.OriginalString);
        Assert.Equal([("tokenvalido", "Attivazione", (string?)null)], _account.Consumi);
    }

    // ---- Recupero password ----

    [Fact]
    public async Task RecoverPassword_EmailInviata()
    {
        var r = await Invia("/Account/RecoverPassword", new() { ["Email"] = "ada@example.com" }, "/Account/RecoverPassword");
        Assert.Contains("Controlla la tua email", await Testo(r));
        Assert.Equal(["ada@example.com"], _account.Reset);
    }

    [Fact]
    public async Task ResetPassword_Post_PasswordDebole_RestaSulForm()
    {
        var r = await Invia("/Account/ResetPassword", new() { ["Token"] = "tokenvalido", ["Password"] = "solelettere", ["ConfirmPassword"] = "solelettere" },
            "/Account/ResetPassword?token=tokenvalido");
        var testo = await Testo(r);
        Assert.Contains("almeno una lettera e un numero", testo);
        Assert.Contains("value=\"tokenvalido\"", testo);
        Assert.Empty(_account.Consumi);
    }

    [Fact]
    public async Task ResetPassword_Post_Ok_EntraConLaNuovaPassword()
    {
        var r = await Invia("/Account/ResetPassword", new() { ["Token"] = "tokenvalido", ["Password"] = "NuovaPassword1", ["ConfirmPassword"] = "NuovaPassword1" },
            "/Account/ResetPassword?token=tokenvalido");
        Assert.Equal("/Account/Profilo", r.Headers.Location!.OriginalString);
        Assert.Equal([("tokenvalido", "Reset", (string?)"NuovaPassword1")], _account.Consumi);
    }

    // ---- Profilo e logout ----

    [Fact]
    public async Task Profilo_SenzaLogin_RedirectLogin()
    {
        var r = await _client.GetAsync("/Account/Profilo");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.StartsWith("https://localhost/Account/Login", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Profilo_MostraDatiEConsensi()
    {
        await EntraComeAda();
        _account.EsitoProfilo = ProfiloAda(Stamp);
        var html = await _client.GetStringAsync("/Account/Profilo");
        Assert.Contains("value=\"Ada\"", html);
        Assert.Matches("id=\"chkPrivacy\"[^>]*checked", html);
        Assert.DoesNotMatch("id=\"chkPrivacyNewsletter\"[^>]*checked", html);
    }

    [Fact]
    public async Task Profilo_Post_AggiornaConConsensi()
    {
        await EntraComeAda();
        _account.EsitoProfilo = ProfiloAda(Stamp);
        var r = await Invia("/Account/Profilo", new() { ["Nome"] = "Adele", ["Cognome"] = "Rossi", ["Privacy"] = "true", ["PrivacyNewsletter"] = "true", ["ConsensoTermini"] = "true" },
            "/Account/Profilo");
        Assert.Equal("/Account/Profilo", r.Headers.Location!.OriginalString);
        var d = Assert.Single(_account.Aggiornamenti);
        Assert.Equal("Adele", d.Nome);
        Assert.Equal(new Dictionary<int, bool> { [1] = true, [2] = true, [3] = false, [16] = true }, d.Consensi);
    }

    [Fact]
    public async Task CambiaPassword_AttualeErrata_Messaggio()
    {
        await EntraComeAda();
        _account.EsitoProfilo = ProfiloAda(Stamp);
        _account.PasswordAttualeGiusta = false;
        var r = await Invia("/Account/CambiaPassword", new() { ["PasswordAttuale"] = "Vecchia12345", ["NuovaPassword"] = "NuovaPassword1", ["ConfermaPassword"] = "NuovaPassword1" },
            "/Account/Profilo");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("La password attuale non è corretta.", await Testo(r));
    }

    [Fact]
    public async Task CambiaPassword_Ok_RinnovaIlCookieConIlNuovoStamp()
    {
        await EntraComeAda();
        _account.EsitoProfilo = ProfiloAda(Stamp);
        var token = await TokenDa("/Account/Profilo");
        _account.EsitoProfilo = ProfiloAda(Guid.NewGuid()); // il Backend cambia lo stamp
        var r = await _client.PostAsync("/Account/CambiaPassword", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["PasswordAttuale"] = "Vecchia12345", ["NuovaPassword"] = "NuovaPassword1", ["ConfermaPassword"] = "NuovaPassword1",
        }));
        Assert.Equal("/Account/Profilo", r.Headers.Location!.OriginalString);
        Assert.True(ImpostaCookieSessione(r));
        Assert.Equal([("Vecchia12345", "NuovaPassword1")], _account.CambiPassword);
    }

    [Fact]
    public async Task Logout_Get_NonEsiste_Post_RimuoveCookie()
    {
        await EntraComeAda();
        _account.EsitoProfilo = ProfiloAda(Stamp);
        Assert.NotEqual(HttpStatusCode.Redirect, (await _client.GetAsync("/Account/Logout")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/Account/Profilo")).StatusCode); // ancora dentro

        var r = await Invia("/Account/Logout", [], "/Account/Profilo");
        Assert.Equal("/", r.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await _client.GetAsync("/Account/Profilo")).StatusCode);
    }
}
