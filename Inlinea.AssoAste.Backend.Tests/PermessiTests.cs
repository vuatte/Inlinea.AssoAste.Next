using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class PermessiTests
{
    [Fact]
    public void Tutti_ContieneIDodiciPermessi()
    {
        Assert.Equal(12, Permessi.Tutti.Count);
        Assert.Equal(
            new[] { "ricerche.visualizza", "ricerche.simula", "richieste.visualizza", "richieste.gestisci", "accessi.gestisci", "accessi.impersona", "email.modelli.gestisci", "prodotti.gestisci", "clienti.visualizza", "clienti.modifica", "impostazioni.gestisci", "notifiche.destinatari.gestisci" }.OrderBy(x => x),
            Permessi.Tutti.OrderBy(x => x));
    }

    [Fact]
    public void Catalogo_ContieneTuttiIPermessi() =>
        Assert.Empty(Permessi.Tutti.Except(AccessiEndpoints.Catalogo.Select(c => c.Codice)));

    [Fact]
    public void PerUtente_EsclAccessiGestisciEImpersona()
    {
        Assert.DoesNotContain("accessi.gestisci", Permessi.PerUtente);
        Assert.DoesNotContain("accessi.impersona", Permessi.PerUtente);
        Assert.DoesNotContain("email.modelli.gestisci", Permessi.PerUtente);
        Assert.DoesNotContain("prodotti.gestisci", Permessi.PerUtente);
        Assert.Equal(6, Permessi.PerUtente.Count);
        Assert.Contains(Permessi.RicercheVisualizza, Permessi.PerUtente);
        Assert.Contains(Permessi.RicercheSimula, Permessi.PerUtente);
        Assert.Contains(Permessi.RichiesteVisualizza, Permessi.PerUtente);
        Assert.Contains(Permessi.RichiesteGestisci, Permessi.PerUtente);
    }

    [Fact]
    public void Seed_AdminHaTuttiIPermessi_UserHaPerUtente()
    {
        using var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();

        var admin = db.Ruoli.Single(r => r.Id == Ruolo.AdminId);
        var user = db.Ruoli.Single(r => r.Id == Ruolo.UserId);
        Assert.True(admin.Sistema);
        Assert.True(user.Sistema);
        Assert.Equal(2, db.Ruoli.Count());

        Assert.Equal(Permessi.Tutti.OrderBy(x => x), db.RuoliPermessi.Where(p => p.RuoloId == Ruolo.AdminId).Select(p => p.Permesso).ToList().OrderBy(x => x));
        Assert.Equal(Permessi.PerUtente.OrderBy(x => x), db.RuoliPermessi.Where(p => p.RuoloId == Ruolo.UserId).Select(p => p.Permesso).ToList().OrderBy(x => x));
    }
}
