using System.Text.Json;
using System.Text.Json.Serialization;

namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster;

// Ridichiarati da Inlinea.AssoAste.BL (il Backend non referenzia BL). Il JSON salvato ha nomi camelCase;
// la lettura e' case-insensitive (vedi OpcJson), quindi le proprieta' sono PascalCase.

/// <summary>Struttura di jsonParameters (cfr. BL/PreferenzeParameters.cs); solo i campi usati dal mapper.</summary>
public record PreferenzeParametri
{
    public string? Provincia { get; init; }
    public string? Regione { get; init; }
    public double? LatitudineNW { get; init; }
    public double? LatitudineSE { get; init; }
    public double? LongitudineNW { get; init; }
    public double? LongitudineSE { get; init; }
    public MapPositionInfo? MapPosition { get; init; }
    public int TabId { get; init; }
    public string? TabName { get; init; }
    public int? CategoriaId { get; init; }
    public decimal? PrezzoDa { get; init; }
    public decimal? PrezzoA { get; init; }
    public int? SuperficieMin { get; init; }
    public int? SuperficieMax { get; init; }
    public decimal? RenditaCatastaleMin { get; init; }
    public decimal? RenditaCatastaleMax { get; init; }
    public decimal? VaniMin { get; init; }
    public decimal? VaniMax { get; init; }
    public int? PianoMin { get; init; }
    public int? PianoMax { get; init; }
    public int? AnnoCostruzioneMin { get; init; }
    public int? AnnoCostruzioneMax { get; init; }
    public int? CamereDaLettoMin { get; init; }
    public int? BagniMin { get; init; }
    public List<string>? CategoriaCatastale { get; init; }
    public List<string>? ClasseEnergetica { get; init; }
    public List<string>? StatoConservazione { get; init; }
    public List<string>? StatoOccupazione { get; init; }
    public List<string>? TipoDiritto { get; init; }
    public List<string>? ConformitaUrbanistica { get; init; }
    public bool? SoloInteraProprieta { get; init; }
    public bool? HasGarage { get; init; }
    public bool? HasPostoAutoScoperto { get; init; }
    public bool? HasCantina { get; init; }
    public bool? HasBalcone { get; init; }
    public bool? HasTerrazzo { get; init; }
    public bool? HasGiardino { get; init; }
    public bool? HasAscensore { get; init; }
    public bool? HasMansarda { get; init; }
    public bool? HasPiscina { get; init; }
    public bool? HasLoggiaPortico { get; init; }
    public bool? HasImpiantoCondizionamento { get; init; }
}

public record MapPositionInfo
{
    public double? LatNW { get; init; }
    public double? LatSE { get; init; }
    public double? LonNW { get; init; }
    public double? LonSE { get; init; }
}

/// <summary>Filtri di /searchannunci (BL/OpenCluster/SearchFilters.cs). I null non vengono serializzati.</summary>
public class SearchFilters
{
    public List<string>? Genere { get; init; }
    public List<string>? Categorie { get; init; }
    public List<string>? Regioni { get; init; }
    public List<string>? Province { get; init; }
    public decimal? PrezzoMin { get; init; }
    public decimal? PrezzoMax { get; init; }
    public string? DataAstaDa { get; init; }
    public double? LatNW { get; init; }
    public double? LatSE { get; init; }
    public double? LngNW { get; init; }
    public double? LngSE { get; init; }
    public decimal? SuperficieMin { get; init; }
    public decimal? SuperficieMax { get; init; }
    public decimal? RenditaCatastaleMin { get; init; }
    public decimal? RenditaCatastaleMax { get; init; }
    public decimal? VaniMin { get; init; }
    public decimal? VaniMax { get; init; }
    public int? PianoMin { get; init; }
    public int? PianoMax { get; init; }
    public int? AnnoCostruzioneMin { get; init; }
    public int? AnnoCostruzioneMax { get; init; }
    public int? CamereDaLettoMin { get; init; }
    public int? BagniMin { get; init; }
    public List<string>? CategoriaCatastale { get; init; }
    public List<string>? ClasseEnergetica { get; init; }
    public List<string>? StatoConservazione { get; init; }
    public List<string>? StatoOccupazione { get; init; }
    public List<string>? TipoDiritto { get; init; }
    public List<string>? ConformitaUrbanistica { get; init; }
    public bool? SoloInteraProprieta { get; init; }
    public string? HasGarage { get; init; }
    public string? HasPostoAutoScoperto { get; init; }
    public string? HasCantina { get; init; }
    public string? HasBalcone { get; init; }
    public string? HasTerrazzo { get; init; }
    public string? HasGiardino { get; init; }
    public string? HasAscensore { get; init; }
    public string? HasMansarda { get; init; }
    public string? HasPiscina { get; init; }
    public string? HasLoggiaPortico { get; init; }
    public string? HasImpiantoCondizionamento { get; init; }
}

public record SearchRequest(SearchFilters Filters, int Page, int PageSize, string SearchMode, IReadOnlyList<string>? RequiredFilters);

public record SearchResponse(int Total, int Page, int PageSize, IReadOnlyList<AnnuncioDto> Rows);

// Nomi JSON di OpenCluster (BL/OpenCluster/AnnuncioDto.cs): minuscoli, tranne total_count e criteri*.
// Lettura tollerante (come il legacy Newtonsoft): tutto nullable, date non ISO -> null, total_count stringa o numero.
public record AnnuncioDto(
    int? Id, [property: JsonConverter(typeof(DataTollerante))] DateTimeOffset? DataCaricamento, string? Categoria, string? TipoProcedura, string? NumeroProcedura,
    string? AnnoProcedura, string? Tribunale, [property: JsonConverter(typeof(DataTollerante))] DateTimeOffset? DataVendita, string? Lotto, string? Genere, string? Link,
    decimal? PrezzoBase, string? Descrizione, string? TipologiaBene, int? IdTipologiaBene, string? DisponibilitaBene,
    double? Latitudine, double? Longitudine, string? Regione, string? Comune, [property: JsonConverter(typeof(DataTollerante))] DateTimeOffset? PubblicatoIl,
    [property: JsonPropertyName("total_count"), JsonConverter(typeof(StringaONumero))] string? TotalCount,
    int? CriteriSoddisfatti, int? CriteriContraddetti, int? CriteriTotali);

public class DataTollerante : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        if (r.TokenType == JsonTokenType.String && DateTimeOffset.TryParse(r.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var d)) return d;
        r.Skip();
        return null;
    }
    public override void Write(Utf8JsonWriter w, DateTimeOffset? v, JsonSerializerOptions o) { if (v is { } d) w.WriteStringValue(d); else w.WriteNullValue(); }
}

public class StringaONumero : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        if (r.TokenType == JsonTokenType.String) return r.GetString();
        if (r.TokenType == JsonTokenType.Number) return System.Text.Encoding.UTF8.GetString(r.ValueSpan);
        r.Skip();
        return null;
    }
    public override void Write(Utf8JsonWriter w, string? v, JsonSerializerOptions o) => w.WriteStringValue(v);
}

public static class OpcJson
{
    public static readonly JsonSerializerOptions Opzioni = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
