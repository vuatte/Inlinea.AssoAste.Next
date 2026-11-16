using System.Reflection;
using System.Text.Json.Serialization;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.PreistruttoriaOfferenti;

namespace Inlinea.AssoAste.Backend.Tests;

public class PreistruttoriaMappingTests
{
    // Campi del DTO che non arrivano dall'entita' (id, bind OData, stato CRM): fuori dal confronto.
    static readonly HashSet<string> Esclusi = ["var_name", "statecode", "statuscode", "var_casoid@odata.bind"];

    static Dictionary<string, object?> Valori(object dto) => dto.GetType().GetProperties()
        .Where(p => !Esclusi.Contains(p.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name))
        .ToDictionary(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name, p => p.GetValue(dto));

    // Riempie ogni proprieta' con un valore diverso per tipo: un campo non mappato resta al valore di default e il confronto fallisce.
    static T Riempito<T>() where T : new()
    {
        var dto = new T();
        var n = 1;
        foreach (var p in typeof(T).GetProperties())
        {
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            object? v = t == typeof(string) ? $"v{n}" : t == typeof(int) ? 806350000 : t == typeof(decimal) ? 10m + n
                : t == typeof(bool) ? true : t == typeof(DateTime) ? new DateTime(2026, 1, 1).AddDays(n) : t == typeof(Guid) ? Guid.NewGuid() : null;
            p.SetValue(dto, v);
            n++;
        }
        return dto;
    }

    [Fact]
    public void Preistruttoria_TuttiICampiFannoAndataERitorno()
    {
        var dto = Riempito<PreistruttoriaDto>();
        var entita = new Preistruttoria();
        PreistruttoriaContract.Applica(entita, dto);
        var ritorno = PreistruttoriaContract.ToDto(entita);
        foreach (var (nome, atteso) in Valori(dto).Where(kv => kv.Key is not ("var_preistruttoriaid" or "_var_casoid_value")))
            Assert.True(Equals(atteso, Valori(ritorno)[nome]), $"Campo perso: {nome}");
    }

    [Fact]
    public void Offerente_TuttiICampiFannoAndataERitorno()
    {
        var dto = Riempito<OfferenteDto>();
        var entita = new Offerente();
        PreistruttoriaContract.Applica(entita, dto);
        var ritorno = PreistruttoriaContract.ToDto(entita);
        foreach (var (nome, atteso) in Valori(dto).Where(kv => kv.Key is not ("var_offerenteid" or "_var_casoid_value")))
            Assert.True(Equals(atteso, Valori(ritorno)[nome]), $"Campo perso: {nome}");
    }

    [Fact]
    public void Patch_NonCancellaICampiNonInviati()
    {
        var p = new Preistruttoria { NumeroCro = "CRO1", Note = "n" };
        PreistruttoriaContract.Applica(p, new PreistruttoriaDto { Note = "nuova" });
        Assert.Equal("CRO1", p.NumeroCro);
        Assert.Equal("nuova", p.Note);
    }
}
