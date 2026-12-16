using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Inlinea.AssoAste.Web.Tests;

public class PagineTests(SitoFactory sito) : IClassFixture<SitoFactory>
{
    // Titoli = ViewBag.SeoTitle dei controller legacy (Home, Page)
    public static TheoryData<string, string> Pagine() => new()
    {
        { "/", "Asso Aste consulenza e supporto specializzato alle aste immobiliari per privati, aziende e professionisti | Assoaste.it" },
        { "/la-nostra-storia", "La nostra storia – Consulenza e supporto strategico" },
        { "/il-nostro-metodo", "La nostra storia - Scopri il nostro metodo " },
        { "/perche-sceglierci", "Competenze multidisciplinari - Asso Aste" },
        { "/cookie-policy", "Cookie, consenso e privacy – Asso Aste" },
        { "/privacy-policy", "Privacy Policy Asso Aste – Come trattiamo i tuoi dati" },
        { "/termini-e-condizioni", "Termini e Condizioni di Servizio – Asso Aste" },
        { "/TerminiCondizioni", "Termini e Condizioni di Servizio – Asso Aste" },
        { "/modulo-tipo-di-recesso", "Modulo tipo di recesso – Asso Aste" },
    };

    static string Html(string s) => WebUtility.HtmlEncode(s);

    [Theory, MemberData(nameof(Pagine))]
    public async Task Pagina_Risponde200_ConTitoloECanonical(string path, string titolo)
    {
        var r = await sito.Client().GetAsync(path);
        var html = await r.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains(titolo.Trim(), WebUtility.HtmlDecode(html));
        Assert.Contains($"<link rel=\"canonical\" href=\"https://www.assoaste.it{path}\"", html);
    }

    [Fact]
    public async Task ContrattoFirmato_Risponde200()
    {
        var r = await sito.Client().GetAsync("/contrattofirmato");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    // DocuSign torna su /contrattofirmato con ?event=...: "firmato" solo con signing_complete.
    [Theory]
    [InlineData("?event=signing_complete", "Contratto firmato", "la firma è avvenuta con successo")]
    [InlineData("?event=Signing_Complete", "Contratto firmato", "la firma è avvenuta con successo")]
    [InlineData("?event=cancel", "Firma non completata", "Può riprendere la firma quando vuole")]
    [InlineData("?event=decline", "Firma rifiutata", "Ha rifiutato di firmare il contratto")]
    [InlineData("?event=session_timeout", "Sessione di firma scaduta", "La sessione di firma è scaduta")]
    [InlineData("?event=ttl_expired", "Sessione di firma scaduta", "La sessione di firma è scaduta")]
    [InlineData("?event=exception", "Firma non completata", "Non risulta che la firma sia stata completata")]
    [InlineData("", "Firma non completata", "Non risulta che la firma sia stata completata")]
    public async Task ContrattoFirmato_MessaggioSecondoEsitoDocuSign(string query, string titolo, string testo)
    {
        var html = WebUtility.HtmlDecode(await sito.Client().GetStringAsync("/contrattofirmato" + query));
        Assert.Contains(titolo, html);
        Assert.Contains(testo, html);
        if (titolo != "Contratto firmato") Assert.DoesNotContain("con successo", html);
    }

    [Fact]
    public async Task Layout_UsaBuildMinificata()
    {
        var html = await sito.Client().GetStringAsync("/la-nostra-storia");
        Assert.Contains("/assets/dist/js/main.min.js", html);
        Assert.Contains("/assets/dist/css/main-style.min.css", html);
        Assert.DoesNotContain("/assets/dev/", html);
    }

    [Theory]
    [InlineData("/Page/privacy-policy")]
    [InlineData("/page/privacy-policy")]
    public async Task PrefissoPage_Redirect301(string path)
    {
        var r = await sito.Client().GetAsync(path);
        Assert.Equal(HttpStatusCode.MovedPermanently, r.StatusCode);
        Assert.Equal("/privacy-policy", r.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task PaginaInesistente_404ConPaginaDiErrore()
    {
        var r = await sito.Client().GetAsync("/non-esiste");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        var html = await r.Content.ReadAsStringAsync();
        Assert.Contains("Errore 404", html);
        // Canonical dell'URL richiesto, non del percorso interno di riesecuzione /Error/404
        Assert.Contains("<link rel=\"canonical\" href=\"https://www.assoaste.it/non-esiste\"", html);
        Assert.DoesNotContain("/Error/404", html);
    }

    [Fact]
    public async Task Eccezione_500SenzaDettagli()
    {
        using var conErrore = sito.WithWebHostBuilder(b => b.UseEnvironment("Production")
            .ConfigureServices(s => s.AddSingleton<IStartupFilter>(new EndpointCheLancia())));
        var r = await conErrore.CreateClient(new() { BaseAddress = new Uri("https://localhost") }).GetAsync("/test-eccezione");
        var html = await r.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.InternalServerError, r.StatusCode);
        Assert.Contains("Errore 500", html);
        Assert.DoesNotContain("segreto-interno", html);
        Assert.DoesNotContain("   at ", html);
    }

    /// <summary>Aggiunge in coda alla pipeline un endpoint che lancia un'eccezione con un messaggio che non deve comparire.</summary>
    sealed class EndpointCheLancia : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Use((HttpContext ctx, RequestDelegate n) => ctx.Request.Path == "/test-eccezione" ? throw new InvalidOperationException("segreto-interno") : n(ctx));
        };
    }

    [Theory]
    [InlineData("completato", "Pagamento ricevuto: riceverà a breve la conferma.")]
    [InlineData("annullato", "Pagamento non completato. Può riprovare dalla sua area riservata.")]
    [InlineData("gia-pagato", "Questa pratica risulta già pagata.")]
    [InlineData("non-disponibile", "Il pagamento non è disponibile per questa pratica. Per assistenza contatti AssoAste.")]
    [InlineData("xyz", "Il pagamento non è disponibile per questa pratica. Per assistenza contatti AssoAste.")]
    [InlineData(null, "Il pagamento non è disponibile per questa pratica. Per assistenza contatti AssoAste.")]
    public async Task Pagamento_MostraMessaggioDellEsito(string? esito, string atteso)
    {
        var r = await sito.Client().GetAsync("/pagamento" + (esito is null ? "" : "?esito=" + esito));
        var html = WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains(atteso, html);
        Assert.Contains("/ListaTicket", html);
        if (esito == "xyz") Assert.DoesNotContain("xyz", html);
    }
}
