using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Impostazioni;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class ImpostazioniTests
{
    static AssoAsteDbContext NuovoDb() =>
        new(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Canale_SenzaRiga_DocuSign()
    {
        using var db = NuovoDb();
        Assert.Equal(CanaleEmailFirma.DocuSign, await new ImpostazioniService(db).CanaleEmailFirma(default));
    }

    [Fact]
    public async Task Canale_ValoreNonValidoNelDb_DocuSign()
    {
        using var db = NuovoDb();
        db.Impostazioni.Add(new Impostazione { Chiave = ImpostazioniService.ChiaveCanaleEmailFirma, Valore = "Piccione" });
        await db.SaveChangesAsync();
        Assert.Equal(CanaleEmailFirma.DocuSign, await new ImpostazioniService(db).CanaleEmailFirma(default));
    }

    [Fact]
    public async Task Imposta_AssoAste_SalvaConAutoreEData()
    {
        using var db = NuovoDb();
        var svc = new ImpostazioniService(db);
        await svc.ImpostaCanaleEmailFirma(CanaleEmailFirma.AssoAste, "DOM\\mario", default);
        Assert.Equal(CanaleEmailFirma.AssoAste, await svc.CanaleEmailFirma(default));
        var riga = await db.Impostazioni.SingleAsync();
        Assert.Equal("DOM\\mario", riga.ModificatoDa);
        Assert.NotNull(riga.ModificatoIl);
    }

    [Fact]
    public async Task Put_ValoreNonValido_400_ValoreIntatto()
    {
        using var db = NuovoDb();
        var svc = new ImpostazioniService(db);
        await svc.ImpostaCanaleEmailFirma(CanaleEmailFirma.AssoAste, "x", default);

        var esito = await ImpostazioniEndpoints.Salva(new ImpostazioniRequest("Piccione"), svc, new(), default);

        Assert.IsType<BadRequest<object>>(esito);
        Assert.Equal(CanaleEmailFirma.AssoAste, await svc.CanaleEmailFirma(default));
    }

    [Fact]
    public async Task Put_ValoreValido_IgnoraMaiuscole_204()
    {
        using var db = NuovoDb();
        var svc = new ImpostazioniService(db);
        var esito = await ImpostazioniEndpoints.Salva(new ImpostazioniRequest("assoaste"), svc, new(), default);
        Assert.IsType<NoContent>(esito);
        Assert.Equal(CanaleEmailFirma.AssoAste, await svc.CanaleEmailFirma(default));
    }

    [Fact]
    public void Permessi_ImpostazioniSoloAdmin()
    {
        Assert.Contains(Permessi.ImpostazioniGestisci, Permessi.Tutti);
        Assert.DoesNotContain(Permessi.ImpostazioniGestisci, Permessi.PerUtente);
    }
}
