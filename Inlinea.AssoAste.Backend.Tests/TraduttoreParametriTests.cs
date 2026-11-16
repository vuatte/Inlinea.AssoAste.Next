using System.Text.RegularExpressions;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;

namespace Inlinea.AssoAste.Backend.Tests;

public class TraduttoreParametriTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void JsonNullOVuoto_RitornaNull(string? json) => Assert.Null(TraduttoreParametri.Traduci(json));

    [Fact]
    public void JsonMalformato_RitornaNull_NonLancia()
    {
        Assert.Null(TraduttoreParametri.Traduci("{ non json"));
        Assert.Null(TraduttoreParametri.Traduci("[1,2]"));
    }

    [Fact]
    public void CampiMancanti_SoloQuelliPresenti()
    {
        var r = TraduttoreParametri.Traduci("""{"comune":"Roma","provincia":null,"categoriaId":null}""")!;
        Assert.Single(r);
        Assert.Equal(new ParametroEtichettato("Comune", "Roma"), r[0]);
    }

    [Fact]
    public void Prezzo_FormattatoInEuroItaliano()
    {
        var r = TraduttoreParametri.Traduci("""{"prezzoDa":150000,"prezzoA":1234567.5}""")!;
        Assert.Contains(new ParametroEtichettato("Prezzo da", "€ 150.000"), r);
        Assert.Contains(new ParametroEtichettato("Prezzo fino a", "€ 1.234.567,5"), r);
    }

    [Fact]
    public void Tipologie_SenzaNomi_MostraID()
    {
        var r = TraduttoreParametri.Traduci("""{"tipologieId":[3,4]}""")!;
        Assert.Equal(new[] { "3", "4" }, r.Where(p => p.Etichetta == "Tipologia n.").Select(p => p.Valore));
    }

    [Fact]
    public void CategoriaId_SenzaNome_EtichettataCategoria_NonTipologia()
    {
        var r = TraduttoreParametri.Traduci("""{"categoriaId":18}""")!;
        Assert.Equal(new ParametroEtichettato("Categoria n.", "18"), Assert.Single(r));
    }

    [Fact]
    public void NomiCampoCorrispondonoA_PreferenzeParameters()
    {
        // Legge il vecchio modello: se non e' raggiungibile (checkout parziale) il test non puo' verificare.
        // Il vecchio modello sta nel repo legacy, cartella sorella di Inlinea.AssoAste.Next (..\Inlinea.AssoAste).
        string? file = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null && file == null; dir = dir.Parent)
            file = new[] { Path.Combine(dir.FullName, "Inlinea.AssoAste.BL", "PreferenzeParameters.cs"),
                           Path.Combine(dir.FullName, "Inlinea.AssoAste", "Inlinea.AssoAste.BL", "PreferenzeParameters.cs") }
                .FirstOrDefault(File.Exists);
        Assert.NotNull(file);
        var src = File.ReadAllText(file!);
        var proprieta = Regex.Matches(src, @"public\s+[\w<>?]+\s+(\w+)\s*\{\s*get").Select(m => m.Groups[1].Value).ToHashSet();
        Assert.NotEmpty(TraduttoreParametri.NomiCampoLetti);
        Assert.All(TraduttoreParametri.NomiCampoLetti, n => Assert.Contains(n, proprieta));
    }
}
