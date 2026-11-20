using Inlinea.AssoAste.Backend.Features.RicercheSalvate;

namespace Inlinea.AssoAste.Backend.Tests;

public class UrlAnnuncioTests
{
    [Theory]
    [InlineData("\"/vendita-asta-appartamento-udine/123\"", "https://astegiudiziarie.it/vendita-asta-appartamento-udine/123")]
    [InlineData("/vendita/123", "https://astegiudiziarie.it/vendita/123")]
    [InlineData("{\"Url\":\"/vendita/9\"}", "https://astegiudiziarie.it/vendita/9")]
    [InlineData("https://www.astegiudiziarie.it/vendita/9", "https://www.astegiudiziarie.it/vendita/9")]
    public void UrlDaRisposta_FormatiDelSito(string risposta, string atteso) =>
        Assert.Equal(atteso, SimulaEndpoint.UrlDaRisposta(risposta));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"\"")]
    [InlineData("{\"altro\":1}")]
    [InlineData("{rotto")]
    [InlineData("https://sito-maligno.it/x")]
    [InlineData("http://astegiudiziarie.it/x")]
    public void UrlDaRisposta_VuotaONonAffidabile_Null(string? risposta) =>
        Assert.Null(SimulaEndpoint.UrlDaRisposta(risposta));
}
