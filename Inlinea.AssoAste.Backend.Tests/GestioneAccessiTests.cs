using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace Inlinea.AssoAste.Backend.Tests;

public class GestioneAccessiTests
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AssoAsteDbContext, string> Nomi = new();

    static (AssoAsteDbContext db, GestioneAccessi svc) Setup()
    {
        var nome = Guid.NewGuid().ToString();
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(nome).Options);
        Nomi.Add(db, nome);
        db.Database.EnsureCreated();
        return (db, new GestioneAccessi(db));
    }

    static async Task<UtenteApp> Utente(AssoAsteDbContext db, string account, bool attivo = true, params Guid[] ruoli)
    {
        var u = new UtenteApp { Account = account, Attivo = attivo };
        foreach (var r in ruoli) u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = r });
        db.UtentiApp.Add(u);
        await db.SaveChangesAsync();
        return u;
    }

    // Contesto nuovo sullo stesso store: verifica lo stato realmente salvato.
    static AssoAsteDbContext Rileggi(AssoAsteDbContext db) =>
        new(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Nomi.TryGetValue(db, out var n) ? n : "").Options);

    [Fact]
    public async Task ImpostaRuoli_TieneUnRuoloEAggiungeUnAltro()
    {
        var (db, svc) = Setup();
        var u = await Utente(db, @"DOM\u", true, Ruolo.UserId);
        Assert.True((await svc.ImpostaRuoliAsync(u.Id, [Ruolo.UserId, Ruolo.AdminId])).Ok);
        using var v = Rileggi(db);
        Assert.Equal(new[] { Ruolo.AdminId, Ruolo.UserId }.Order(), v.UtentiRuoli.Where(r => r.UtenteId == u.Id).Select(r => r.RuoloId).AsEnumerable().Order());
    }

    [Fact]
    public async Task ModificaRuolo_TienePermessoEAggiungeUnAltro()
    {
        var (db, svc) = Setup();
        var id = (await svc.CreaRuoloAsync(new("Revisori", null, [Permessi.RicercheVisualizza, Permessi.RichiesteVisualizza]))).Id!.Value;
        Assert.True((await svc.ModificaRuoloAsync(id, new("Revisori", null, [Permessi.RicercheVisualizza, Permessi.RicercheSimula]))).Ok);
        using var v = Rileggi(db);
        Assert.Equal(new[] { Permessi.RicercheSimula, Permessi.RicercheVisualizza }.Order(), v.RuoliPermessi.Where(p => p.RuoloId == id).Select(p => p.Permesso).AsEnumerable().Order());
    }

    [Fact]
    public async Task ImpostaRuoli_RuoloInesistente_NonValido()
    {
        var (db, svc) = Setup();
        var u = await Utente(db, @"DOM\u", true, Ruolo.UserId);
        Assert.Equal(EsitoCodice.NonValido, (await svc.ImpostaRuoliAsync(u.Id, [Ruolo.UserId, Guid.NewGuid()])).Codice);
        Assert.Equal(EsitoCodice.NonValido, (await svc.ImpostaRuoliAsync(u.Id, null!)).Codice);
        using var v = Rileggi(db);
        Assert.Equal([Ruolo.UserId], v.UtentiRuoli.Where(r => r.UtenteId == u.Id).Select(r => r.RuoloId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Preautorizza_AccountVuotoOSoloSpazi_NonValido(string account)
    {
        var (db, svc) = Setup();
        Assert.Equal(EsitoCodice.NonValido, (await svc.PreautorizzaAsync(account, [Ruolo.UserId])).Codice);
        Assert.Equal(EsitoCodice.NonValido, (await svc.PreautorizzaAsync(null!, [Ruolo.UserId])).Codice);
        Assert.Empty(db.UtentiApp);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreaRuolo_NomeVuotoOSoloSpazi_NonValido(string nome)
    {
        var (db, svc) = Setup();
        var prima = db.Ruoli.Count();
        Assert.Equal(EsitoCodice.NonValido, (await svc.CreaRuoloAsync(new(nome, null, []))).Codice);
        Assert.Equal(EsitoCodice.NonValido, (await svc.CreaRuoloAsync(new("X", null, null!))).Codice);
        Assert.Equal(prima, db.Ruoli.Count());
    }

    [Fact]
    public async Task ImpostaRuoli_ListaVuota_SuUltimoAdmin_Conflitto()
    {
        var (db, svc) = Setup();
        var admin = await Utente(db, @"DOM\a", true, Ruolo.AdminId);
        Assert.Equal(EsitoCodice.Conflitto, (await svc.ImpostaRuoliAsync(admin.Id, [])).Codice);
        using var v = Rileggi(db);
        Assert.Contains(v.UtentiRuoli, r => r.UtenteId == admin.Id && r.RuoloId == Ruolo.AdminId);
    }

    [Fact]
    public async Task NonSiRimuoveAdminAllUltimoAdmin()
    {
        var (db, svc) = Setup();
        var admin = await Utente(db, @"DOM\a", true, Ruolo.AdminId);
        var e = await svc.ImpostaRuoliAsync(admin.Id, [Ruolo.UserId]);
        Assert.False(e.Ok);
        Assert.Equal(EsitoCodice.Conflitto, e.Codice);
        Assert.Contains(db.UtentiRuoli, r => r.UtenteId == admin.Id && r.RuoloId == Ruolo.AdminId);

        await Utente(db, @"DOM\b", true, Ruolo.AdminId); // con un secondo admin effettivo si puo'
        Assert.True((await svc.ImpostaRuoliAsync(admin.Id, [Ruolo.UserId])).Ok);
    }

    [Fact]
    public async Task NonSiDisattivaUltimoAdminAttivo()
    {
        var (db, svc) = Setup();
        var admin = await Utente(db, @"DOM\a", true, Ruolo.AdminId);
        await Utente(db, @"DOM\off", false, Ruolo.AdminId); // admin disattivo: non e' "effettivo"
        var e = await svc.ImpostaAttivoAsync(admin.Id, false);
        Assert.Equal(EsitoCodice.Conflitto, e.Codice);
        Assert.True(db.UtentiApp.Single(u => u.Id == admin.Id).Attivo);

        Assert.True((await svc.ImpostaAttivoAsync(admin.Id, true)).Ok);
    }

    [Fact]
    public async Task RuoloDiSistema_NonSiEliminaNonSiRinomina()
    {
        var (db, svc) = Setup();
        Assert.Equal(EsitoCodice.Conflitto, (await svc.EliminaRuoloAsync(Ruolo.UserId)).Codice);
        Assert.Equal(EsitoCodice.Conflitto, (await svc.ModificaRuoloAsync(Ruolo.UserId, new("Altro", null, [Permessi.RicercheVisualizza]))).Codice);
        Assert.Equal("User", db.Ruoli.Single(r => r.Id == Ruolo.UserId).Nome);
    }

    [Fact]
    public async Task RuoloUser_PermessiEDescrizioneModificabili()
    {
        var (db, svc) = Setup();
        Assert.True((await svc.ModificaRuoloAsync(Ruolo.UserId, new("User", "Solo lettura", [Permessi.RicercheVisualizza]))).Ok);
        var v = db.Ruoli.Include(r => r.Permessi).AsNoTracking().Single(r => r.Id == Ruolo.UserId);
        Assert.Equal(("User", "Solo lettura"), (v.Nome, v.Descrizione));
        Assert.Equal([Permessi.RicercheVisualizza], v.Permessi.Select(p => p.Permesso));
    }

    [Fact]
    public async Task RuoloAdmin_NonSiModifica()
    {
        var (db, svc) = Setup();
        Assert.Equal(EsitoCodice.Conflitto, (await svc.ModificaRuoloAsync(Ruolo.AdminId, new("Admin", null, [Permessi.RicercheVisualizza]))).Codice);
        Assert.Equal(Permessi.Tutti.Count, db.RuoliPermessi.Count(p => p.RuoloId == Ruolo.AdminId));
    }

    [Fact]
    public async Task RuoloConUtenti_NonSiElimina()
    {
        var (db, svc) = Setup();
        var id = (await svc.CreaRuoloAsync(new("Revisori", null, [Permessi.RicercheVisualizza]))).Id!.Value;
        await Utente(db, @"DOM\r", true, id);
        Assert.Equal(EsitoCodice.Conflitto, (await svc.EliminaRuoloAsync(id)).Codice);

        db.UtentiRuoli.RemoveRange(db.UtentiRuoli.Where(r => r.RuoloId == id));
        await db.SaveChangesAsync();
        Assert.True((await svc.EliminaRuoloAsync(id)).Ok);
        Assert.DoesNotContain(db.Ruoli, r => r.Id == id);
    }

    [Fact]
    public async Task PermessoSconosciuto_Rifiutato()
    {
        var (db, svc) = Setup();
        var e = await svc.CreaRuoloAsync(new("X", null, ["inventato.permesso"]));
        Assert.Equal(EsitoCodice.NonValido, e.Codice);
        Assert.DoesNotContain(db.Ruoli, r => r.Nome == "X");
    }

    [Fact]
    public async Task RuoloDuplicato_Conflitto_ModificaERuoloNormale_Ok()
    {
        var (db, svc) = Setup();
        Assert.True((await svc.CreaRuoloAsync(new("Revisori", "d", [Permessi.RicercheVisualizza]))).Ok);
        Assert.Equal(EsitoCodice.Conflitto, (await svc.CreaRuoloAsync(new(" revisori ", null, []))).Codice);
        var id = db.Ruoli.Single(r => r.Nome == "Revisori").Id;
        Assert.True((await svc.ModificaRuoloAsync(id, new("Revisori", "nuova", [Permessi.RichiesteVisualizza]))).Ok);
        Assert.Equal([Permessi.RichiesteVisualizza], db.RuoliPermessi.Where(p => p.RuoloId == id).Select(p => p.Permesso));
    }

    [Fact]
    public async Task Preautorizza_AccountGiaEsistente_Conflitto()
    {
        var (db, svc) = Setup();
        await Utente(db, @"DOM\Mario", true, Ruolo.UserId);
        var e = await svc.PreautorizzaAsync(@" dom\MARIO ", [Ruolo.UserId]);
        Assert.Equal(EsitoCodice.Conflitto, e.Codice);
        Assert.Single(db.UtentiApp);
    }

    [Fact]
    public async Task Preautorizza_PoiPrimoAccesso_StessaRiga()
    {
        var (db, svc) = Setup();
        Assert.True((await svc.PreautorizzaAsync(@"DOM\Luca", [Ruolo.AdminId])).Ok);
        var accessi = new AccessoService(db, new MemoryCache(new MemoryCacheOptions()), new ConfigurationBuilder().Build(), TimeProvider.System);
        var a = await accessi.RisolviAsync(@"dom\luca", default);
        Assert.Single(db.UtentiApp);
        Assert.Equal(["Admin"], a!.Ruoli);
    }
}
