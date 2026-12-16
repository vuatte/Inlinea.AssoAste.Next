using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public sealed class AllegatiRichiestaTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-allegati-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    [Fact]
    public async Task ApriAllegato_SoloDellaRichiestaGiusta_ENullSeIlFileManca()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var storage = new FileSystemAllegatoStorage(_radice);
        var c = new Contatto { Nome = "Mario" };
        var mia = new Incident { ContattoId = c.Id };
        var altra = new Incident { ContattoId = c.Id };
        var attivita = new Attivita { IncidentId = mia.Id, Tipo = TipoAttivita.Email };
        var presente = new AttivitaAllegato { AttivitaId = attivita.Id, NomeFile = "contratto.pdf", Mime = "application/pdf", Percorso = Path.Combine("x", "contratto.pdf"), Dimensione = 3 };
        var mancante = new AttivitaAllegato { AttivitaId = attivita.Id, NomeFile = "perso.pdf", Percorso = Path.Combine("x", "perso.pdf") };
        attivita.Allegati.AddRange([presente, mancante]);
        db.AddRange(c, mia, altra, attivita);
        await db.SaveChangesAsync();
        await storage.Sovrascrivi(presente.Percorso, new MemoryStream([1, 2, 3]));

        await using (var a = await IncidentEndpoints.ApriAllegato(db, storage, mia.Id, presente.Id, default))
        {
            Assert.NotNull(a);
            Assert.Equal("contratto.pdf", a.NomeFile);
            Assert.Equal(3, a.Stream.Length);
        }
        Assert.Null(await IncidentEndpoints.ApriAllegato(db, storage, altra.Id, presente.Id, default)); // ID di un'altra richiesta
        Assert.Null(await IncidentEndpoints.ApriAllegato(db, storage, mia.Id, mancante.Id, default)); // file sparito dallo storage
        Assert.Null(await IncidentEndpoints.ApriAllegato(db, storage, mia.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task AggiungiNota_ConAllegato_SalvaFileEMimeDallEstensione_SenzaNienteRifiuta()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var storage = new FileSystemAllegatoStorage(_radice);
        var c = new Contatto { Nome = "Mario" };
        var inc = new Incident { ContattoId = c.Id };
        db.AddRange(c, inc);
        await db.SaveChangesAsync();
        var u = new System.Security.Claims.ClaimsPrincipal();
        var ass = new AssegnazioneService(db);
        var file = new Microsoft.AspNetCore.Http.FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", "..\\verbale.pdf") { Headers = new Microsoft.AspNetCore.Http.HeaderDictionary(), ContentType = "text/html" };

        var vuota = Assert.IsAssignableFrom<Microsoft.AspNetCore.Http.IStatusCodeHttpResult>(await IncidentEndpoints.AggiungiNota(inc.Id, "  ", null, u, db, storage, ass, default));
        Assert.Equal(400, vuota.StatusCode);
        await IncidentEndpoints.AggiungiNota(inc.Id, null, file, u, db, storage, ass, default);

        var all = Assert.Single(db.AttivitaAllegati);
        Assert.Equal("verbale.pdf", all.NomeFile);
        Assert.Equal("application/pdf", all.Mime);
        Assert.Equal(3, all.Dimensione);
        Assert.True(storage.Esiste(all.Percorso, 3));
    }
}
