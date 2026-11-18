using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests.Email;

public class ValoriDaRichiestaTests
{
    [Fact]
    public async Task RiempieClienteETicket_LasciaGliEsempiPerILink()
    {
        using var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var c = new Contatto { Nome = "Anna", Cognome = "Bianchi", Email = "anna@example.com" };
        var i = new Incident { ContattoId = c.Id, Contatto = c, TicketNumberCrm = "CAS-00001-ZZZ", NumeroProcedura = "12", AnnoProcedura = "2024", IdAsta = "A-1" };
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, Nome = "Analisi preliminare" });
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, Nome = "Valutazione costi" });
        db.Contatti.Add(c);
        db.Incidenti.Add(i);
        await db.SaveChangesAsync();

        var d = CatalogoEmail.Trova("preistruttoria-consulente")!;
        var ctx = (await ValoriDaRichiesta.Carica(db, i.Id, CatalogoEmail.Esempio(d)))!;

        Assert.Equal("Anna", ctx.Valori["Cliente.Nome"]);
        Assert.Equal("Bianchi", ctx.Valori["Cliente.Cognome"]);
        Assert.Equal("CAS-00001-ZZZ", ctx.Valori["Richiesta.Ticket"]);
        Assert.Equal("12/2024", ctx.Valori["Richiesta.Ruolo"]);
        Assert.Equal("A-1", ctx.Valori["Richiesta.IdAsta"]);
        Assert.Equal(["Analisi preliminare", "Valutazione costi"], ctx.Elenchi["Elenco.Servizi"].Select(r => r.Testo));
        Assert.Equal(CatalogoEmail.Esempio(d).Valori["Link.Allegati"], ctx.Valori["Link.Allegati"]);
        Assert.Equal(i.Id, ctx.IncidentId);
    }

    [Fact]
    public async Task RichiestaInesistente_Null()
    {
        using var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Assert.Null(await ValoriDaRichiesta.Carica(db, Guid.NewGuid(), ContestoEmail.Vuoto));
    }
}
