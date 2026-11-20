using System.Net;

namespace Inlinea.AssoAste.Web.Tests;

public class SoluzioniTests(SitoFactory sito) : IClassFixture<SitoFactory>
{
    // Titoli = ViewBag.SeoTitle del SoluzioniController legacy; null = l'azione legacy non imposta il titolo
    public static TheoryData<string, string?> Soluzioni() => new()
    {
        { "/supporto-tecnico-operativo-al-professionista", "Supporto tecnico operativo al professionista – Asso Aste" },
        { "/vendere-nel-privato", "Verifiche tecniche e legali per evitare sorprese e blocchi durante la trattativa di vendita di beni immobili e mobili – Asso Aste" },
        { "/prepara-la-vendita", "Prepara la vendita – Verifiche tecniche e legali Asso Aste" },
        { "/ottimizza-il-valore-fiscale", "Strategia fiscale e ottimizzazione imposte – Asso Aste" },
        { "/ristruttura-il-debito-e-rilancia", "Crisi d’impresa e risanamento – Supporto specialistico Asso Aste" },
        { "/concludi-la-tua-vendita-privata", "Concludi la tua vendita privata in sicurezza – Asso Aste" },
        { "/pianifica-l-acquisto", "Pianifica il tuo acquisto affidandoti ad Asso Aste" },
        { "/verifica-prima-di-acquistare", "Verifica e tutela il tuo acquisto – Asso Aste" },
        { "/investi-in-aziende-da-rilanciare", "Investi in aziende da rilanciare - Asso Aste al tuo fianco" },
        { "/come-acquistare-in-asta-old", "Supporto per aste telematiche – Asso Aste" },
        { "/come-acquistare-in-asta", "Trovare, comprendere, partecipare – Asso Aste" },
        { "/consulenza-specializzata", null },
        { "/assistenza-offerta-telematica", null },
    };

    [Theory, MemberData(nameof(Soluzioni))]
    public async Task Soluzione_Risponde200_ConTitolo(string path, string? titolo)
    {
        var r = await sito.Client().GetAsync(path);
        var html = WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        if (titolo is not null) Assert.Contains(titolo, html);
    }

    [Fact]
    public async Task ComeAcquistare_ConIdAsta_200()
    {
        var r = await sito.Client().GetAsync("/come-acquistare-in-asta?idAsta=123");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }
}
