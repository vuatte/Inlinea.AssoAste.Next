using System.Text.Json;
using Inlinea.AssoAste.Backend.Features.Accessi;

namespace Inlinea.AssoAste.Backend.Tests;

public class AccessiUtentiDtoTests
{
    [Fact]
    public void UltimoAccesso_SerializzatoConZ_ancheSeLettoDalDbSenzaKind()
    {
        // datetime2 torna dal DB con Kind=Unspecified: senza Z il Client lo leggerebbe come ora locale.
        var u = new UtenteApp { Account = "D\\u", UltimoAccesso = new DateTime(2026, 11, 12, 10, 0, 0, DateTimeKind.Unspecified) };
        var json = JsonSerializer.Serialize(AccessiEndpoints.MappaUtente(u), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"ultimoAccesso\":\"2026-11-12T10:00:00Z\"", json);
    }

    [Fact]
    public void UltimoAccesso_Null_RestaNull()
    {
        var json = JsonSerializer.Serialize(AccessiEndpoints.MappaUtente(new UtenteApp { Account = "D\\u" }), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"ultimoAccesso\":null", json);
    }
}
