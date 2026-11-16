using System.Text.RegularExpressions;

namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster;

// Porting di OpenClusterAPI.MapToSearchFilters (DAL/Repository/OpenClusterAPI.cs).
public static partial class RicercaMapper
{
    // OpenClusterAPI.cs r.86-111 (CategoriaMap): idTipologiaBene -> valore esatto di "categoria".
    static readonly Dictionary<int, string> CategoriaMap = new()
    {
        [1] = "Immobile Residenziale", [2] = "Immobile Commerciale", [3] = "Immobile Industriale", [4] = "Impianto Sportivo",
        [5] = "Altra Categoria", [6] = "Autoveicoli E Cicli", [7] = "Nautica", [8] = "Macchinari, Utensili, Materie Prime",
        [9] = "Informatica E Elettronica", [10] = "Arredamento ed Elettrodomestici",
        [11] = "Arte, Oreficeria, Orologeria, Antiquariato", [12] = "Abbigliamento E Calzature", [13] = "Altra Categoria",
        [17] = "Quota Societaria", [18] = "Cessione e Affitto D'Azienda", [19] = "Altra Categoria",
        [20] = "Marchi", [21] = "Brevetti", [22] = "Altra Categoria",
    };

    // OpenClusterAPI.cs r.117-124 (GenereMap)
    static readonly Dictionary<int, string> GenereMap = new()
    {
        [1] = "Immobili", [2] = "Mobili", [3] = "Valori-Crediti", [4] = "Aziende", [5] = "Altro",
    };

    // OpenClusterAPI.cs r.126-139 (MapGenere). Differenza voluta: il legacy ripiega su "Immobili"; qui, senza
    // indicazioni, il genere manca e la ricerca non e' eseguibile (Mappa -> null).
    static string? Genere(PreferenzeParametri p)
    {
        if (GenereMap.TryGetValue(p.TabId, out var g)) return g;
        var label = p.TabName?.Trim();
        if (string.Equals(label, "Valori/Crediti", StringComparison.OrdinalIgnoreCase)) return "Valori-Crediti";
        return !string.IsNullOrEmpty(label) && GenereMap.Values.Contains(label) ? label : null;
    }

    // OpenClusterAPI.cs r.225-234: "Provincia di Pisa" -> "Pisa".
    [GeneratedRegex(@"^\s*(provincia|citt[àa]\s+metropolitana)\s+(di|del|della|dell['’]|dei|degli|delle)\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PrefissoProvincia();

    static string NormalizzaProvincia(string provincia)
    {
        var n = PrefissoProvincia().Replace(provincia, string.Empty).Trim();
        return n.Length > 0 ? n : provincia.Trim();
    }

    // r.237-241: OpenCluster vuole la stringa "Si"/"No", non un booleano.
    static string? SiNo(bool? v) => v is null ? null : v.Value ? "Si" : "No";

    public static SearchRequest? Mappa(PreferenzeParametri p, DateOnly oggi)
    {
        var genere = Genere(p);
        if (genere is null) return null;

        // r.146-161: i campi piatti vincono su mapPosition; il bbox si usa solo senza provincia/regione.
        var latNW = p.LatitudineNW ?? p.MapPosition?.LatNW;
        var latSE = p.LatitudineSE ?? p.MapPosition?.LatSE;
        var lngNW = p.LongitudineNW ?? p.MapPosition?.LonNW;
        var lngSE = p.LongitudineSE ?? p.MapPosition?.LonSE;
        var haProvinciaORegione = !string.IsNullOrWhiteSpace(p.Regione) || !string.IsNullOrWhiteSpace(p.Provincia);
        var usaBbox = latNW.HasValue && latSE.HasValue && lngNW.HasValue && lngSE.HasValue && !haProvinciaORegione;

        var categoria = p.CategoriaId is { } id && CategoriaMap.TryGetValue(id, out var c) ? c : null;

        var f = new SearchFilters
        {
            Genere = [genere],
            Categorie = categoria is null ? null : [categoria],
            Regioni = !string.IsNullOrWhiteSpace(p.Regione) ? [p.Regione] : null,
            Province = !string.IsNullOrWhiteSpace(p.Provincia) ? [NormalizzaProvincia(p.Provincia)] : null,
            // r.175-176, 183-184: i limiti del form (0 / 5.000.000 / 500) significano "nessun filtro".
            PrezzoMin = p.PrezzoDa > 0 ? p.PrezzoDa : null,
            PrezzoMax = p.PrezzoA < 5000000 ? p.PrezzoA : null,
            LatNW = usaBbox ? latNW : null,
            LatSE = usaBbox ? latSE : null,
            LngNW = usaBbox ? lngNW : null,
            LngSE = usaBbox ? lngSE : null,
            SuperficieMin = p.SuperficieMin > 0 ? p.SuperficieMin : null,
            SuperficieMax = p.SuperficieMax < 500 ? p.SuperficieMax : null,
            RenditaCatastaleMin = p.RenditaCatastaleMin,
            RenditaCatastaleMax = p.RenditaCatastaleMax,
            VaniMin = p.VaniMin,
            VaniMax = p.VaniMax,
            PianoMin = p.PianoMin,
            PianoMax = p.PianoMax,
            AnnoCostruzioneMin = p.AnnoCostruzioneMin,
            AnnoCostruzioneMax = p.AnnoCostruzioneMax,
            CamereDaLettoMin = p.CamereDaLettoMin,
            BagniMin = p.BagniMin,
            CategoriaCatastale = p.CategoriaCatastale,
            ClasseEnergetica = p.ClasseEnergetica,
            StatoConservazione = p.StatoConservazione,
            StatoOccupazione = p.StatoOccupazione,
            TipoDiritto = p.TipoDiritto,
            ConformitaUrbanistica = p.ConformitaUrbanistica,
            SoloInteraProprieta = p.SoloInteraProprieta,
            HasGarage = SiNo(p.HasGarage),
            HasPostoAutoScoperto = SiNo(p.HasPostoAutoScoperto),
            HasCantina = SiNo(p.HasCantina),
            HasBalcone = SiNo(p.HasBalcone),
            HasTerrazzo = SiNo(p.HasTerrazzo),
            HasGiardino = SiNo(p.HasGiardino),
            HasAscensore = SiNo(p.HasAscensore),
            HasMansarda = SiNo(p.HasMansarda),
            HasPiscina = SiNo(p.HasPiscina),
            HasLoggiaPortico = SiNo(p.HasLoggiaPortico),
            HasImpiantoCondizionamento = SiNo(p.HasImpiantoCondizionamento),
            DataAstaDa = oggi.ToString("yyyy-MM-dd"),
        };

        // Come sito e SendMail (SearchController r.178, SendMail r.419-427): page 1, 25 per pagina, "flexible".
        return new SearchRequest(f, 1, 25, "flexible", null);
    }
}
