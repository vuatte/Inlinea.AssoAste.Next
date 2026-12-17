using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Notifiche;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class DestinatariStaffTests
{
    static AssoAsteDbContext NuovoDb() => new(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact] public void Valida_Corretto_Null() => Assert.Null(DestinatariStaffEndpoints.Valida(new("Commerciale", "commerciale@assoaste.it", true)));

    [Theory]
    [InlineData(" ", "a@b.it")] [InlineData("Commerciale", "")] [InlineData("Commerciale", "non-un-indirizzo")]
    public void Valida_DatiNonValidi_Errore(string nome, string email) => Assert.NotNull(DestinatariStaffEndpoints.Valida(new(nome, email, true)));

    [Fact]
    public async Task EmailGiaPresente_IgnoraMaiuscoleESpazi_Errore()
    {
        using var db = NuovoDb();
        var d = new DestinatarioStaff { Nome = "Vendite", Email = "vendite@x.it" };
        db.DestinatariStaff.Add(d);
        await db.SaveChangesAsync();

        Assert.True(await DestinatariStaffEndpoints.EmailDuplicata(db, " Vendite@X.it ", null, default));
        Assert.False(await DestinatariStaffEndpoints.EmailDuplicata(db, " Vendite@X.it ", d.Id, default));
    }

    [Fact]
    public async Task Elimina_RimuoveICollegamentiAiPacchetti()
    {
        using var db = NuovoDb();
        var p = new Prodotto { Nome = "Analisi" };
        var d = new DestinatarioStaff { Nome = "Vendite", Email = "vendite@x.it" };
        db.AddRange(p, d, new ProdottoDestinatarioStaff { ProdottoId = p.Id, DestinatarioStaffId = d.Id });
        await db.SaveChangesAsync();

        await db.ProdottiDestinatariStaff.ToListAsync(); // InMemory propaga la cascata solo ai dipendenti tracciati
        db.DestinatariStaff.Remove(d);
        await db.SaveChangesAsync();

        Assert.Empty(db.ProdottiDestinatariStaff);
    }

    [Fact]
    public void Permessi_NotificheDestinatari_SoloAdmin()
    {
        Assert.Contains(Permessi.NotificheDestinatariGestisci, Permessi.Tutti);
        Assert.DoesNotContain(Permessi.NotificheDestinatariGestisci, Permessi.PerUtente);
    }
}
