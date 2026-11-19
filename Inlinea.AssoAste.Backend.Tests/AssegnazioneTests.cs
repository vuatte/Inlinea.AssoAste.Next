using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class AssegnazioneTests
{
    static (AssoAsteDbContext db, AssegnazioneService ass, IncidentStateService stati, Incident inc) Setup(int statoId = 1)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        var contatto = new Contatto();
        var inc = new Incident { ContattoId = contatto.Id, StatoId = statoId };
        db.AddRange(contatto, inc);
        db.SaveChanges();
        var ass = new AssegnazioneService(db);
        return (db, ass, new IncidentStateService(db, ass), inc);
    }

    static ClaimsPrincipal Utente(params (string tipo, string valore)[] claims) =>
        new(new ClaimsIdentity(claims.Select(c => new Claim(c.tipo, c.valore)), "test"));

    [Fact]
    public void AccountStaff_JwtStaff_RestituisceNome() =>
        Assert.Equal("DOM\\mario", AssegnazioneService.AccountStaff(Utente((ClaimTypes.Name, "DOM\\mario"))));

    [Fact]
    public void AccountStaff_TokenServizio_Null() =>
        Assert.Null(AssegnazioneService.AccountStaff(Utente((ClaimTypes.Name, "sito"), (ServiceTokenFilter.AllowedControllersClaim, "incidenti"))));

    [Fact]
    public void AccountStaff_SoloAllowedNetworks_Null() =>
        Assert.Null(AssegnazioneService.AccountStaff(Utente((ClaimTypes.Name, "sito"), (ServiceTokenFilter.AllowedNetworksClaim, "10.0.0.0/8"))));

    [Fact]
    public void AccountStaff_SenzaNome_Null() =>
        Assert.Null(AssegnazioneService.AccountStaff(Utente()));

    [Fact]
    public async Task Assegna_PrimaVolta_ImpostaCampiERigaTimeline()
    {
        var (db, ass, _, inc) = Setup();
        db.UtentiApp.Add(new UtenteApp { Account = "DOM\\Mario", NomeVisualizzato = "Mario Rossi" });
        db.SaveChanges();

        await ass.Assegna(inc, "DOM\\mario", default);
        await db.SaveChangesAsync();

        Assert.Equal("DOM\\mario", inc.AssegnatoA);
        Assert.NotNull(inc.AssegnatoIl);
        var riga = Assert.Single(db.Attivita);
        Assert.Equal(TipoAttivita.Sistema, riga.Tipo);
        Assert.Equal(OrigineAttivita.Sistema, riga.Origine);
        Assert.Equal("DOM\\mario", riga.Autore);
        Assert.Equal("Presa in carico da Mario Rossi", riga.Oggetto);
    }

    [Fact]
    public async Task Assegna_StessoAccountMaiuscoleDiverse_NessunaNuovaRiga()
    {
        var (db, ass, _, inc) = Setup();
        await ass.Assegna(inc, "DOM\\mario", default);
        await db.SaveChangesAsync();
        await ass.Assegna(inc, "DOM\\MARIO", default);
        await db.SaveChangesAsync();

        Assert.Single(db.Attivita);
    }

    [Fact]
    public async Task Assegna_AltroAccount_RigaConNomeDaAccount()
    {
        var (db, ass, _, inc) = Setup();
        await ass.Assegna(inc, "DOM\\mario", default);
        await ass.Assegna(inc, "DOM\\luigi", default);
        await db.SaveChangesAsync();

        Assert.Equal("DOM\\luigi", inc.AssegnatoA);
        Assert.Equal(2, db.Attivita.Count());
        Assert.Contains(db.Attivita, a => a.Oggetto == "Presa in carico da luigi");
    }

    [Fact]
    public async Task Applica_ConAssegnaA_AssegnaNelloStessoSalvataggio()
    {
        var (db, _, stati, inc) = Setup(statoId: 4);
        await stati.Applica(inc.Id, "LavorazioneIniziata", "DOM\\mario", manuale: true, assegnaA: "DOM\\mario");

        var salvata = db.Incidenti.AsNoTracking().Single(i => i.Id == inc.Id);
        Assert.Equal("DOM\\mario", salvata.AssegnatoA);
        Assert.Equal(2, db.Attivita.Count()); // cambio stato + presa in carico
    }

    [Fact]
    public async Task Applica_TransizioneRifiutata_NonAssegna()
    {
        var (db, _, stati, inc) = Setup(statoId: 1);
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => stati.Applica(inc.Id, "Completata", "DOM\\mario", manuale: true, assegnaA: "DOM\\mario"));

        Assert.Null(db.Incidenti.AsNoTracking().Single(i => i.Id == inc.Id).AssegnatoA);
        Assert.Empty(db.Attivita);
    }

    [Fact]
    public async Task Forza_ConAssegnaA_Assegna()
    {
        var (db, _, stati, inc) = Setup(statoId: 2);
        await stati.Forza(inc.Id, 4, "verificato al telefono", "DOM\\mario", assegnaA: "DOM\\mario");

        Assert.Equal("DOM\\mario", db.Incidenti.AsNoTracking().Single(i => i.Id == inc.Id).AssegnatoA);
    }
}
