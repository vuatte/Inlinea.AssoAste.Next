using Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster;

namespace Inlinea.AssoAste.Backend.Tests;

public class RicercaMapperTests
{
    static readonly DateOnly Oggi = new(2026, 11, 12);
    static PreferenzeParametri Base() => new() { TabId = 1 };

    [Fact]
    public void GenereAssente_RitornaNull() => Assert.Null(RicercaMapper.Mappa(new PreferenzeParametri(), Oggi));

    [Fact]
    public void Genere_DaTabIdENome()
    {
        Assert.Equal("Valori-Crediti", RicercaMapper.Mappa(new() { TabName = "Valori/Crediti" }, Oggi)!.Filters.Genere!.Single());
        Assert.Equal("Mobili", RicercaMapper.Mappa(new() { TabId = 2 }, Oggi)!.Filters.Genere!.Single());
    }

    [Fact]
    public void Default_Pagina1_25_Flexible()
    {
        var r = RicercaMapper.Mappa(Base(), Oggi)!;
        Assert.Equal((1, 25, "flexible"), (r.Page, r.PageSize, r.SearchMode));
    }

    [Fact]
    public void ProvinciaERegione_HannoPrioritaSulBbox()
    {
        var bbox = new MapPositionInfo { LatNW = 44, LatSE = 43, LonNW = 10, LonSE = 11 };
        var conProvincia = RicercaMapper.Mappa(Base() with { Provincia = "Provincia di Pisa", MapPosition = bbox }, Oggi)!.Filters;
        Assert.Equal("Pisa", conProvincia.Province!.Single());
        Assert.Null(conProvincia.LatNW);
        Assert.Null(conProvincia.LngSE);

        var soloBbox = RicercaMapper.Mappa(Base() with { MapPosition = bbox }, Oggi)!.Filters;
        Assert.Equal((44, 43, 10, 11), (soloBbox.LatNW, soloBbox.LatSE, soloBbox.LngNW, soloBbox.LngSE));
    }

    [Fact]
    public void PrezzoESuperficieAiLimitiMassimi_Ignorati()
    {
        var f = RicercaMapper.Mappa(Base() with { PrezzoDa = 0, PrezzoA = 5000000, SuperficieMin = 0, SuperficieMax = 500 }, Oggi)!.Filters;
        Assert.Null(f.PrezzoMin); Assert.Null(f.PrezzoMax); Assert.Null(f.SuperficieMin); Assert.Null(f.SuperficieMax);

        var g = RicercaMapper.Mappa(Base() with { PrezzoDa = 1000, PrezzoA = 200000, SuperficieMin = 50, SuperficieMax = 120 }, Oggi)!.Filters;
        Assert.Equal((1000m, 200000m, 50m, 120m), (g.PrezzoMin, g.PrezzoMax, g.SuperficieMin, g.SuperficieMax));
    }

    [Fact]
    public void BoolDiventanoSiNo()
    {
        var f = RicercaMapper.Mappa(Base() with { HasGarage = true, HasCantina = false }, Oggi)!.Filters;
        Assert.Equal("Si", f.HasGarage);
        Assert.Equal("No", f.HasCantina);
        Assert.Null(f.HasBalcone);
    }

    [Fact]
    public void DataAstaDa_EOggi() =>
        Assert.Equal("2026-11-12", RicercaMapper.Mappa(Base(), Oggi)!.Filters.DataAstaDa);

    [Fact]
    public void CategoriaId_MappataSuNomeOpenCluster() =>
        Assert.Equal("Immobile Residenziale", RicercaMapper.Mappa(Base() with { CategoriaId = 1 }, Oggi)!.Filters.Categorie!.Single());
}
