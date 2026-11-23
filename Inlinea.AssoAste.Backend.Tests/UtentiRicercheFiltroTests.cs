using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class UtentiRicercheFiltroTests
{
    static AssoAsteDbContext Db() =>
        new(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    static AnagraficaLegacy Ana(int id, Guid? gid = null, bool attivo = true, string cognome = "Rossi") =>
        new() { Id = id, Nome = "Mario", Cognome = cognome, Email = $"u{id}@example.test", GlobalId = gid, Attivo = attivo };

    static RicercaSalvataLegacy Ric(int id, int ana, DateTime ins, DateTime? vis = null) =>
        new() { IdRicercaSalvata = id, IdAnagrafica = ana, DataInserimento = ins, DataUltimaVisualizzazione = vis };

    [Fact]
    public async Task TelefonoPreferisceCellulare_PoiTelefono()
    {
        using var db = Db();
        var g1 = Guid.NewGuid(); var g2 = Guid.NewGuid();
        db.AnagraficheLegacy.AddRange(Ana(1, g1), Ana(2, g2));
        db.RicercheLegacy.AddRange(Ric(1, 1, DateTime.Today), Ric(2, 2, DateTime.Today));
        db.Contatti.AddRange(
            new Contatto { AnagraficaGlobalId = g1, Cellulare = "300", Telefono = "011" },
            new Contatto { AnagraficaGlobalId = g2, Cellulare = " ", Telefono = "022" });
        await db.SaveChangesAsync();

        var r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, null, 1, 25, "cognome", default);
        Assert.Equal("300", r.Items.Single(i => i.IdAnagrafica == 1).Telefono);
        Assert.Equal("022", r.Items.Single(i => i.IdAnagrafica == 2).Telefono);
    }

    [Fact]
    public async Task UtenteSenzaContatto_TelefonoNull()
    {
        using var db = Db();
        db.AnagraficheLegacy.Add(Ana(1, Guid.NewGuid()));
        db.RicercheLegacy.Add(Ric(1, 1, DateTime.Today));
        await db.SaveChangesAsync();

        var r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, null, 1, 25, null, default);
        Assert.Null(Assert.Single(r.Items).Telefono);
    }

    [Fact]
    public async Task SoloConRicerche_AncheNonAttivi_UltimaVisualizzazioneConCoalesce_OrdineDecrescente()
    {
        using var db = Db();
        db.AnagraficheLegacy.AddRange(Ana(1), Ana(2), Ana(3, attivo: false), Ana(4));
        db.RicercheLegacy.AddRange(
            Ric(1, 1, new DateTime(2025, 1, 1), new DateTime(2025, 6, 1)),
            Ric(2, 1, new DateTime(2025, 1, 2), null),
            Ric(3, 2, new DateTime(2025, 9, 1), null),
            Ric(4, 3, new DateTime(2025, 9, 1)));
        await db.SaveChangesAsync();

        var r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, null, 1, 25, null, default);
        Assert.Equal(3, r.Total); // l'utente 4 non ha ricerche
        Assert.Equal(new[] { 2, 3, 1 }, r.Items.Select(i => i.IdAnagrafica));
        Assert.False(r.Items[1].Attivo);
        Assert.Equal(2, r.Items[2].NumeroRicerche);
        Assert.Equal(new DateTime(2025, 6, 1), r.Items[2].UltimaVisualizzazione);
    }

    [Fact]
    public async Task Elenco_SenzaFiltri_IncludeUtentiSenzaRicercheENonAttivi()
    {
        using var db = Db();
        db.AnagraficheLegacy.AddRange(Ana(1), Ana(2), Ana(3, attivo: false));
        db.RicercheLegacy.Add(Ric(1, 1, new DateTime(2025, 1, 1)));
        await db.SaveChangesAsync();

        var r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, false, null, 1, 25, "cognome", default);
        Assert.Equal(3, r.Total);
        var senza = r.Items.Single(i => i.IdAnagrafica == 3);
        Assert.Equal((0, (DateTime?)null, false), (senza.NumeroRicerche, senza.UltimaVisualizzazione, senza.Attivo));
        Assert.True(r.Items.Single(i => i.IdAnagrafica == 1).Attivo);
    }

    [Fact]
    public async Task Elenco_SoloConRicerche_EscludeChiNonNeHa()
    {
        using var db = Db();
        db.AnagraficheLegacy.AddRange(Ana(1), Ana(2));
        db.RicercheLegacy.Add(Ric(1, 1, new DateTime(2025, 1, 1)));
        await db.SaveChangesAsync();
        Assert.Equal(new[] { 1 }, (await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, null, 1, 25, null, default)).Items.Select(i => i.IdAnagrafica));
    }

    [Fact]
    public async Task Elenco_SortUltimaVisualizzazioneDesc_SenzaRicercheInFondo()
    {
        using var db = Db();
        db.AnagraficheLegacy.AddRange(Ana(1), Ana(2), Ana(3));
        db.RicercheLegacy.AddRange(Ric(1, 2, new DateTime(2025, 1, 1)), Ric(2, 3, new DateTime(2025, 6, 1)));
        await db.SaveChangesAsync();
        Assert.Equal(new[] { 3, 2, 1 }, (await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, false, null, 1, 25, null, default)).Items.Select(i => i.IdAnagrafica));
    }

    [Theory]
    [InlineData("o'brien")]
    [InlineData("100%")]
    [InlineData("a_b")]
    [InlineData("[x]")]
    public async Task TestoConApiciPercentoUnderscore_NonLancia(string q)
    {
        using var db = Db();
        db.AnagraficheLegacy.Add(Ana(1));
        db.RicercheLegacy.Add(Ric(1, 1, DateTime.Today));
        await db.SaveChangesAsync();
        var r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, q, 1, 25, null, default);
        Assert.Equal(0, r.Total);
    }

    static async Task<int[]> Cerca(AssoAsteDbContext db, string q) =>
        (await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, q, 1, 25, "cognome", default)).Items.Select(i => i.IdAnagrafica).ToArray();

    // utente 1 (cellulare con spazi), 2 (fisso con trattino), 3 (senza GlobalId), 4 (due contatti entrambi con "333")
    static async Task<AssoAsteDbContext> ConTelefoni()
    {
        var db = Db();
        var g = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();
        db.AnagraficheLegacy.AddRange(Ana(1, g[1], cognome: "Alfa"), Ana(2, g[2], cognome: "Beta"), Ana(3, null, cognome: "Gamma"), Ana(4, g[4], cognome: "Delta"));
        db.RicercheLegacy.AddRange(Ric(1, 1, DateTime.Today), Ric(2, 2, DateTime.Today), Ric(3, 3, DateTime.Today), Ric(4, 4, DateTime.Today));
        db.Contatti.AddRange(
            new Contatto { AnagraficaGlobalId = g[1], Cellulare = "320 111 2222" },
            new Contatto { AnagraficaGlobalId = g[2], Telefono = "011-555-6677" },
            new Contatto { AnagraficaGlobalId = g[4], Cellulare = "333 900 0001" },
            new Contatto { AnagraficaGlobalId = g[4], Telefono = "0333900002" });
        await db.SaveChangesAsync();
        return db;
    }

    [Fact] public async Task Q_TrovaPerCellulare() { using var db = await ConTelefoni(); Assert.Equal(new[] { 1 }, await Cerca(db, "1112222")); }
    [Fact] public async Task Q_TrovaPerTelefonoFisso() { using var db = await ConTelefoni(); Assert.Equal(new[] { 2 }, await Cerca(db, "5556677")); }

    [Fact]
    public async Task Q_NumeroConSpazi_TrovaNumeroSenzaSpazi_EViceversa()
    {
        using var db = await ConTelefoni();
        Assert.Equal(new[] { 1 }, await Cerca(db, "320 111-2222")); // digitato con spazi/trattino, DB con spazi
        Assert.Equal(new[] { 2 }, await Cerca(db, "0115556677"));   // digitato senza, DB con trattini
    }

    [Fact] public async Task Q_TroppoCorto_NonMatchaTuttiITelefoni() { using var db = await ConTelefoni(); Assert.Empty(await Cerca(db, "7")); }

    [Fact]
    public async Task Q_NomeContinuaAFunzionare()
    {
        using var db = await ConTelefoni();
        Assert.Equal(new[] { 3 }, await Cerca(db, "Gamma")); // senza GlobalId: trovata per cognome
        Assert.Equal(new[] { 3 }, await Cerca(db, "u3@example"));
    }

    [Fact] public async Task Q_AnagraficaConPiuContatti_UnaRigaSola() { using var db = await ConTelefoni(); Assert.Equal(new[] { 4 }, await Cerca(db, "333900")); }

    // utente 1: 3 ricerche, cognome Zeta, ultima 2025-03; utente 2: 1 ricerca, Alfa, ultima 2025-09; utente 3: 2 ricerche, Mu, ultima 2025-01
    static async Task<AssoAsteDbContext> ConTreUtenti()
    {
        var db = Db();
        db.AnagraficheLegacy.AddRange(Ana(1, cognome: "Zeta"), Ana(2, cognome: "Alfa"), Ana(3, cognome: "Mu"));
        db.RicercheLegacy.AddRange(
            Ric(1, 1, new DateTime(2025, 1, 1)), Ric(2, 1, new DateTime(2025, 2, 1)), Ric(3, 1, new DateTime(2025, 3, 1)),
            Ric(4, 2, new DateTime(2025, 9, 1)),
            Ric(5, 3, new DateTime(2025, 1, 1)), Ric(6, 3, new DateTime(2025, 1, 1)));
        await db.SaveChangesAsync();
        return db;
    }

    static async Task<int[]> Ordina(AssoAsteDbContext db, string? sort) =>
        (await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, null, 1, 25, sort, default)).Items.Select(i => i.IdAnagrafica).ToArray();

    // Il Client invia "numeroRicerche" / "-numeroRicerche".
    [Fact] public async Task Sort_NumeroRicerche_Ascendente() { using var db = await ConTreUtenti(); Assert.Equal(new[] { 2, 3, 1 }, await Ordina(db, "numeroRicerche")); }
    [Fact] public async Task Sort_NumeroRicerche_Discendente() { using var db = await ConTreUtenti(); Assert.Equal(new[] { 1, 3, 2 }, await Ordina(db, "-numeroRicerche")); }
    [Fact] public async Task Sort_Cognome_Ascendente() { using var db = await ConTreUtenti(); Assert.Equal(new[] { 2, 3, 1 }, await Ordina(db, "cognome")); }
    [Fact] public async Task Sort_Cognome_Discendente() { using var db = await ConTreUtenti(); Assert.Equal(new[] { 1, 3, 2 }, await Ordina(db, "-cognome")); }
    [Fact] public async Task Sort_Predefinito_UltimaVisualizzazioneDecrescente() { using var db = await ConTreUtenti(); Assert.Equal(new[] { 2, 1, 3 }, await Ordina(db, null)); }

    [Fact]
    public async Task PageEnorme_NonLancia_RestituisceUltimaPaginaClampata()
    {
        using var db = await ConTreUtenti();
        var r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, null, int.MaxValue, 100, null, default);
        Assert.Equal(3, r.Total);
        Assert.Empty(r.Items);
    }

    [Fact]
    public async Task ColonneLegacyNull_ElencoEScheda_NonLanciano()
    {
        using var db = Db();
        db.AnagraficheLegacy.AddRange(
            new AnagraficaLegacy { Id = 1, Attivo = true }, // tutto NULL tranne Attivo
            new AnagraficaLegacy { Id = 2, Attivo = null, Cognome = "NonAttivo" });
        db.RicercheLegacy.AddRange(
            new RicercaSalvataLegacy { IdRicercaSalvata = 1, IdAnagrafica = 1 }, // date, flag e json NULL
            new RicercaSalvataLegacy { IdRicercaSalvata = 2, IdAnagrafica = 2, DataInserimento = DateTime.Today });
        await db.SaveChangesAsync();

        var r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, "x", 1, 25, "cognome", default);
        Assert.Equal(0, r.Total); // ricerca testuale su colonne NULL: nessuna eccezione
        r = await UtentiRicerche.ElencoAsync(db, db.RicercheLegacy, true, null, 1, 25, null, default);
        Assert.Equal(2, r.Total);
        var item = r.Items.Single(i => i.IdAnagrafica == 1);
        Assert.Null(item.Cognome);
        Assert.Null(item.UltimaVisualizzazione);
        Assert.False(r.Items.Single(i => i.IdAnagrafica == 2).Attivo); // attivo NULL = non attivo, ma elencato

        var res = await UtentiRicerche.SchedaAsync(1, db, default);
        var ok = Assert.IsAssignableFrom<Microsoft.AspNetCore.Http.IValueHttpResult>(res);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public void PageSize_Limitato1_100()
    {
        Assert.Equal(1, UtentiRicerche.LimitaPageSize(0));
        Assert.Equal(100, UtentiRicerche.LimitaPageSize(5000));
        Assert.Equal(25, UtentiRicerche.LimitaPageSize(null));
    }
}
