using System.Globalization;
using System.Text.Json;

namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate;

public record ParametroEtichettato(string Etichetta, string Valore);

// Traduce jsonParameters (struttura di Inlinea.AssoAste.BL/PreferenzeParameters, ridichiarata qui: il Backend non
// referenzia BL) in coppie etichetta/valore per il back-office. Mai lancia: JSON assente o malformato -> null.
public static class TraduttoreParametri
{
    enum Tipo { Testo, Numero, Euro, Si, Lista }

    // (nome JSON, etichetta, tipo, valore "di default" del form da non mostrare: il vecchio sito lo salva comunque)
    static readonly (string Nome, string Etichetta, Tipo Tipo, decimal? Ignora)[] Campi =
    [
        ("indirizzo", "Indirizzo", Tipo.Testo, null),
        ("comune", "Comune", Tipo.Testo, null),
        ("provincia", "Provincia", Tipo.Testo, null),
        ("regione", "Regione", Tipo.Testo, null),
        ("tabName", "Genere", Tipo.Testo, null),
        ("categoriaName", "Categoria", Tipo.Testo, null),
        ("tipologieName", "Tipologie", Tipo.Lista, null),
        ("prezzoDa", "Prezzo da", Tipo.Euro, 0),
        ("prezzoA", "Prezzo fino a", Tipo.Euro, 5000000), // 5.000.000 = "nessun massimo" (cfr. OpenClusterAPI.MapToSearchFilters)
        ("superficieMin", "Superficie min (m²)", Tipo.Numero, 0),
        ("superficieMax", "Superficie max (m²)", Tipo.Numero, 500),
        ("renditaCatastaleMin", "Rendita catastale min", Tipo.Euro, null),
        ("renditaCatastaleMax", "Rendita catastale max", Tipo.Euro, null),
        ("vaniMin", "Vani min", Tipo.Numero, null),
        ("vaniMax", "Vani max", Tipo.Numero, null),
        ("pianoMin", "Piano min", Tipo.Numero, null),
        ("pianoMax", "Piano max", Tipo.Numero, null),
        ("annoCostruzioneMin", "Anno costruzione min", Tipo.Testo, null),
        ("annoCostruzioneMax", "Anno costruzione max", Tipo.Testo, null),
        ("camereDaLettoMin", "Camere da letto min", Tipo.Numero, null),
        ("bagniMin", "Bagni min", Tipo.Numero, null),
        ("categoriaCatastale", "Categoria catastale", Tipo.Lista, null),
        ("classeEnergetica", "Classe energetica", Tipo.Lista, null),
        ("statoConservazione", "Stato di conservazione", Tipo.Lista, null),
        ("statoOccupazione", "Stato di occupazione", Tipo.Lista, null),
        ("tipoDiritto", "Tipo di diritto", Tipo.Lista, null),
        ("conformitaUrbanistica", "Conformita urbanistica", Tipo.Lista, null),
        ("soloInteraProprieta", "Solo piena proprieta", Tipo.Si, null),
        ("hasGarage", "Garage", Tipo.Si, null),
        ("hasPostoAutoScoperto", "Posto auto scoperto", Tipo.Si, null),
        ("hasCantina", "Cantina", Tipo.Si, null),
        ("hasBalcone", "Balcone", Tipo.Si, null),
        ("hasTerrazzo", "Terrazzo", Tipo.Si, null),
        ("hasGiardino", "Giardino", Tipo.Si, null),
        ("hasAscensore", "Ascensore", Tipo.Si, null),
        ("hasMansarda", "Mansarda", Tipo.Si, null),
        ("hasPiscina", "Piscina", Tipo.Si, null),
        ("hasLoggiaPortico", "Loggia/portico", Tipo.Si, null),
        ("hasImpiantoCondizionamento", "Impianto di condizionamento", Tipo.Si, null),
    ];

    // Altri campi letti a mano (ID senza nome salvato).
    static readonly string[] CampiId = ["categoriaId", "tipologieId"];

    // Per il test di allineamento con PreferenzeParameters.
    public static IEnumerable<string> NomiCampoLetti => Campi.Select(c => c.Nome).Concat(CampiId);

    static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    public static IReadOnlyList<ParametroEtichettato>? Traduci(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
            var root = doc.RootElement;
            var r = new List<ParametroEtichettato>();

            foreach (var (nome, etichetta, tipo, ignora) in Campi)
            {
                if (!root.TryGetProperty(nome, out var v) || v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) continue;
                var s = Formatta(v, tipo, ignora);
                if (!string.IsNullOrWhiteSpace(s)) r.Add(new(etichetta, s));
            }

            // shortcut: nomi non risolvibili, mostrare ID (il JSON salva i nomi; se mancano non c'e' tabella o API da cui ricavarli)
            if (!Presente(root, "categoriaName") && root.TryGetProperty("categoriaId", out var cid) && cid.ValueKind == JsonValueKind.Number)
                r.Add(new("Categoria n.", cid.GetRawText()));
            if (!Presente(root, "tipologieName") && root.TryGetProperty("tipologieId", out var tid) && tid.ValueKind == JsonValueKind.Array)
                r.AddRange(tid.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number).Select(e => new ParametroEtichettato("Tipologia n.", e.GetRawText())));

            return r;
        }
        catch (JsonException) { return null; }
    }

    static bool Presente(JsonElement root, string nome) =>
        root.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Array ? v.GetArrayLength() > 0
        : root.TryGetProperty(nome, out v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString());

    static string? Formatta(JsonElement v, Tipo tipo, decimal? ignora)
    {
        switch (tipo)
        {
            case Tipo.Testo:
                return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null;
            case Tipo.Lista:
                return v.ValueKind == JsonValueKind.Array
                    ? string.Join(", ", v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()))
                    : null;
            case Tipo.Si:
                return v.ValueKind == JsonValueKind.True ? "Sì" : null;
            default:
                if (v.ValueKind != JsonValueKind.Number || !v.TryGetDecimal(out var d) || d == ignora) return null;
                var n = d.ToString("#,##0.##", It);
                return tipo == Tipo.Euro ? "€ " + n : n;
        }
    }
}
