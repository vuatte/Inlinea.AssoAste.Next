using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

/// <summary>
/// SQL Server restituisce datetime2 senza Kind: le nostre tabelle salvano UTC (DateTime.UtcNow), quindi in lettura vanno marcate Utc
/// (il JSON esce con la "Z" e il browser converte all'ora locale). Le tabelle legacy del vecchio sito restano come sono.
/// </summary>
public class DateUtcTests
{
    static DbContextOptions<AssoAsteDbContext> Opzioni() =>
        new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    [Fact]
    public void TabelleNostre_LetteComeUtc()
    {
        var opz = Opzioni();
        var senzaKind = DateTime.SpecifyKind(new DateTime(2026, 9, 22, 12, 8, 16), DateTimeKind.Unspecified);
        Guid id;
        using (var db = new AssoAsteDbContext(opz))
        {
            db.Database.EnsureCreated();
            var c = new Contatto();
            var i = new Incident { ContattoId = c.Id, StatoId = 1, CreatoIl = senzaKind };
            db.AddRange(c, i);
            db.IncidentAssegnatari.Add(new IncidentAssegnatario { IncidentId = i.Id, Account = "DOM\\mario", AssegnatoIl = senzaKind });
            db.Attivita.Add(new Attivita { IncidentId = i.Id, Tipo = TipoAttivita.Nota, Data = senzaKind });
            db.SaveChanges();
            id = i.Id;
        }
        using var letto = new AssoAsteDbContext(opz);
        var inc = letto.Incidenti.Single(x => x.Id == id);
        Assert.Equal(DateTimeKind.Utc, inc.CreatoIl.Kind);
        Assert.Equal(DateTimeKind.Utc, letto.IncidentAssegnatari.Single().AssegnatoIl.Kind);
        Assert.Equal(new DateTime(2026, 9, 22, 12, 8, 16), inc.CreatoIl); // stesso istante, cambia solo il Kind
        Assert.Equal(DateTimeKind.Utc, letto.Attivita.Single().Data.Kind);
    }

    [Fact]
    public void TabelleLegacy_RestanoSenzaKind()
    {
        var opz = Opzioni();
        var senzaKind = DateTime.SpecifyKind(new DateTime(2026, 5, 1, 9, 0, 0), DateTimeKind.Unspecified);
        using (var db = new AssoAsteDbContext(opz))
        {
            db.Database.EnsureCreated();
            db.RicercheLegacy.Add(new RicercaSalvataLegacy { IdRicercaSalvata = 1, IdAnagrafica = 1, DataInserimento = senzaKind });
            db.SaveChanges();
        }
        using var letto = new AssoAsteDbContext(opz);
        Assert.Equal(DateTimeKind.Unspecified, letto.RicercheLegacy.Single().DataInserimento!.Value.Kind);
    }
}
