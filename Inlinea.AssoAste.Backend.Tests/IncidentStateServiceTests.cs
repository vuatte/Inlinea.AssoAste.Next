using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class IncidentStateServiceTests
{
    // shortcut: provider InMemory (niente SQL reale: sequence e indici filtrati non provati), upgrade a Testcontainers quando c'e' Docker sul build agent.
    static (AssoAsteDbContext db, IncidentStateService svc, Guid id) Setup(int statoId = 1)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        var contatto = new Contatto();
        var inc = new Incident { ContattoId = contatto.Id, StatoId = statoId };
        db.AddRange(contatto, inc);
        db.SaveChanges();
        return (db, new IncidentStateService(db, new AssegnazioneService(db)), inc.Id);
    }

    [Fact]
    public async Task EventoAutomaticoValido_CambiaStatoEScriveTimeline()
    {
        var (db, svc, id) = Setup();
        var s = await svc.Applica(id, "PraticaCreata", "sistema");
        Assert.Equal("InAttesaAttivazione", s.Codice);
        var riga = Assert.Single(db.Attivita);
        Assert.Equal(TipoAttivita.CambioStato, riga.Tipo);
        Assert.Equal(OrigineAttivita.Sistema, riga.Origine);
    }

    [Fact]
    public async Task EventoNonAmmessoDalloStato_Rifiutato()
    {
        var (db, svc, id) = Setup();
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Applica(id, "Completata", "sistema", manuale: true));
        Assert.Empty(db.Attivita);
    }

    [Fact]
    public async Task EventoRiservatoAlloStaff_RifiutatoSeNonManuale()
    {
        var (_, svc, id) = Setup(statoId: 4);
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Applica(id, "LavorazioneIniziata", "sistema"));
        var s = await svc.Applica(id, "LavorazioneIniziata", "mario", manuale: true);
        Assert.Equal("LavorazioneIniziata", s.Codice);
    }

    [Fact]
    public async Task Forzatura_SenzaMotivoRifiutata_ConMotivoTracciata()
    {
        var (db, svc, id) = Setup();
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Forza(id, 4, "  ", "mario"));
        await svc.Forza(id, 4, "caso particolare", "mario");
        var riga = Assert.Single(db.Attivita);
        Assert.Contains("caso particolare", riga.Corpo);
        Assert.Equal("mario", riga.Autore);
    }

    [Fact]
    public async Task Forzatura_StessoStatoOStatoInesistente_Rifiutata()
    {
        var (_, svc, id) = Setup();
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Forza(id, 1, "x", "mario"));
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Forza(id, 99, "x", "mario"));
    }

    [Fact]
    public async Task RichiestaInesistente_NotFound() =>
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Setup().svc.Applica(Guid.NewGuid(), "PraticaCreata", "sistema"));
}
