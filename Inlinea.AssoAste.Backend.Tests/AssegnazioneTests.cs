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

    static List<string> Assegnati(AssoAsteDbContext db, Guid id) =>
        db.IncidentAssegnatari.AsNoTracking().Where(a => a.IncidentId == id).Select(a => a.Account).ToList();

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
    public async Task AssegnaSeLibera_Libera_AggiungeERigaTimeline()
    {
        var (db, ass, _, inc) = Setup();
        db.UtentiApp.Add(new UtenteApp { Account = "DOM\\Mario", NomeVisualizzato = "Mario Rossi" });
        db.SaveChanges();

        await ass.AssegnaSeLibera(inc, "DOM\\mario", default);
        await db.SaveChangesAsync();

        Assert.Equal(["DOM\\mario"], Assegnati(db, inc.Id));
        var riga = Assert.Single(db.Attivita);
        Assert.Equal(TipoAttivita.Sistema, riga.Tipo);
        Assert.Equal(OrigineAttivita.Sistema, riga.Origine);
        Assert.Equal("DOM\\mario", riga.Autore);
        Assert.Equal("Presa in carico da Mario Rossi", riga.Oggetto);
    }

    [Fact]
    public async Task AssegnaSeLibera_GiaAssegnata_NonAggiunge()
    {
        var (db, ass, _, inc) = Setup();
        await ass.AssegnaSeLibera(inc, "DOM\\mario", default);
        await db.SaveChangesAsync();
        await ass.AssegnaSeLibera(inc, "DOM\\luigi", default);
        await db.SaveChangesAsync();

        Assert.Equal(["DOM\\mario"], Assegnati(db, inc.Id));
        Assert.Single(db.Attivita);
    }

    [Fact]
    public async Task AssegnaSeLibera_DueVolteSenzaSalvare_UnaSola()
    {
        // es. più azioni nella stessa unità di lavoro: il primo Add non ancora salvato conta
        var (db, ass, _, inc) = Setup();
        await ass.AssegnaSeLibera(inc, "DOM\\mario", default);
        await ass.AssegnaSeLibera(inc, "DOM\\luigi", default);
        await db.SaveChangesAsync();

        Assert.Equal(["DOM\\mario"], Assegnati(db, inc.Id));
    }

    [Fact]
    public async Task Aggiungi_MaiuscoleDiverse_Idempotente()
    {
        var (db, ass, _, inc) = Setup();
        Assert.True(await ass.Aggiungi(inc, "DOM\\mario", "DOM\\mario", default));
        await db.SaveChangesAsync();
        Assert.False(await ass.Aggiungi(inc, "DOM\\MARIO", "DOM\\MARIO", default));
        await db.SaveChangesAsync();

        Assert.Single(Assegnati(db, inc.Id));
        Assert.Equal("Presa in carico da mario", Assert.Single(db.Attivita).Oggetto);
    }

    [Fact]
    public async Task Aggiungi_Collega_RigaAggiuntoDa()
    {
        var (db, ass, _, inc) = Setup();
        await ass.Aggiungi(inc, "DOM\\mario", "DOM\\mario", default);
        await ass.Aggiungi(inc, "DOM\\luigi", "DOM\\mario", default);
        await db.SaveChangesAsync();

        Assert.Equal(2, Assegnati(db, inc.Id).Count);
        Assert.Contains(db.Attivita, a => a.Oggetto == "luigi aggiunto da mario" && a.Autore == "DOM\\mario");
    }

    [Fact]
    public async Task Rimuovi_SeStesso_RigaHaLasciato()
    {
        var (db, ass, _, inc) = Setup();
        await ass.Aggiungi(inc, "DOM\\mario", "DOM\\mario", default);
        await db.SaveChangesAsync();
        Assert.True(await ass.Rimuovi(inc, "DOM\\MARIO", "DOM\\mario", default));
        await db.SaveChangesAsync();

        Assert.Empty(Assegnati(db, inc.Id));
        Assert.Contains(db.Attivita, a => a.Oggetto == "mario ha lasciato la pratica");
    }

    [Fact]
    public async Task Rimuovi_Altro_RigaRimossoDa()
    {
        var (db, ass, _, inc) = Setup();
        await ass.Aggiungi(inc, "DOM\\luigi", "DOM\\luigi", default);
        await db.SaveChangesAsync();
        await ass.Rimuovi(inc, "DOM\\luigi", "DOM\\mario", default);
        await db.SaveChangesAsync();

        Assert.Contains(db.Attivita, a => a.Oggetto == "luigi rimosso da mario");
    }

    [Fact]
    public async Task Rimuovi_Assente_False()
    {
        var (db, ass, _, inc) = Setup();
        Assert.False(await ass.Rimuovi(inc, "DOM\\mario", "DOM\\mario", default));
        await db.SaveChangesAsync();
        Assert.Empty(db.Attivita);
    }

    [Fact]
    public async Task Rimuovi_Ultimo_PoiAssegnaSeLiberaRiassegna()
    {
        var (db, ass, _, inc) = Setup();
        await ass.Aggiungi(inc, "DOM\\mario", "DOM\\mario", default);
        await db.SaveChangesAsync();
        await ass.Rimuovi(inc, "DOM\\mario", "DOM\\mario", default);
        await db.SaveChangesAsync();
        await ass.AssegnaSeLibera(inc, "DOM\\luigi", default);
        await db.SaveChangesAsync();

        Assert.Equal(["DOM\\luigi"], Assegnati(db, inc.Id));
    }

    [Fact]
    public async Task AccountStaffValido_Sconosciuto_Null()
    {
        var (db, ass, _, _) = Setup();
        db.UtentiApp.Add(new UtenteApp { Account = "DOM\\Mario" });
        db.SaveChanges();
        Assert.Null(await ass.AccountStaffValido("DOM\\nessuno", default));
    }

    [Fact]
    public async Task AccountStaffValido_Disattivato_Null()
    {
        // un disattivato assegnato terrebbe la pratica "non libera" senza che nessuno la segua
        var (db, ass, _, _) = Setup();
        db.UtentiApp.Add(new UtenteApp { Account = "DOM\\Mario", Attivo = false });
        db.SaveChanges();
        Assert.Null(await ass.AccountStaffValido("DOM\\Mario", default));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task AccountStaffValido_Vuoto_Null(string? account) =>
        Assert.Null(await Setup().ass.AccountStaffValido(account, default));

    [Fact]
    public async Task AccountStaffValido_MaiuscoleDiverse_Canonico()
    {
        var (db, ass, _, _) = Setup();
        db.UtentiApp.Add(new UtenteApp { Account = "DOM\\Mario" });
        db.SaveChanges();
        Assert.Equal("DOM\\Mario", await ass.AccountStaffValido(" dom\\MARIO ", default));
    }

    [Fact]
    public async Task Applica_ConAssegnaA_AssegnaNelloStessoSalvataggio()
    {
        var (db, _, stati, inc) = Setup(statoId: 4);
        await stati.Applica(inc.Id, "LavorazioneIniziata", "DOM\\mario", manuale: true, assegnaA: "DOM\\mario");

        Assert.Equal(["DOM\\mario"], Assegnati(db, inc.Id));
        Assert.Equal(2, db.Attivita.Count()); // cambio stato + presa in carico
    }

    [Fact]
    public async Task Applica_TransizioneRifiutata_NonAssegna()
    {
        var (db, _, stati, inc) = Setup(statoId: 1);
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => stati.Applica(inc.Id, "Completata", "DOM\\mario", manuale: true, assegnaA: "DOM\\mario"));

        Assert.Empty(Assegnati(db, inc.Id));
        Assert.Empty(db.Attivita);
    }

    [Fact]
    public async Task Forza_ConAssegnaA_Assegna()
    {
        var (db, _, stati, inc) = Setup(statoId: 2);
        await stati.Forza(inc.Id, 4, "verificato al telefono", "DOM\\mario", assegnaA: "DOM\\mario");

        Assert.Equal(["DOM\\mario"], Assegnati(db, inc.Id));
    }
}
