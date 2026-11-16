using System.Text.Json;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contatti;

namespace Inlinea.AssoAste.Backend.Tests;

public class ContactMappingTests
{
    [Fact]
    public void Patch_AggiornaSoloIlCampoInviato()
    {
        var c = new Contatto { Nome = "Mario", Email = "m@x.it" };
        var globalId = Guid.NewGuid();
        // Il sito invia {"var_globalidentifier": "...", "statecode": 0}: gli altri campi non devono sparire.
        ContactEndpoints.Applica(c, JsonSerializer.Deserialize<ContactDto>($$"""{"var_globalidentifier":"{{globalId}}","statecode":0}""")!);
        Assert.Equal(globalId, c.AnagraficaGlobalId);
        Assert.Equal("Mario", c.Nome);
        Assert.Equal("m@x.it", c.Email);
    }

    [Fact]
    public void Json_UsaINomiDelCrm()
    {
        var json = JsonSerializer.Serialize(ContactEndpoints.ToDto(new Contatto { Email = "a@b.it", PartitaIva = "123", Attivo = false }));
        Assert.Contains("\"emailaddress1\":\"a@b.it\"", json);
        Assert.Contains("\"var_vatcode\":\"123\"", json);
        Assert.Contains("\"statecode\":1", json);
        Assert.Contains("\"contactid\"", json);
    }
}
