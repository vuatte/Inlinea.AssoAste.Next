using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests.Email;

public sealed class GestioneModelliEmailTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-modelli-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    AssoAsteDbContext _db = null!;
    FileSystemAllegatoStorage Storage => new(_radice);

    async Task<GestioneModelliEmail> Setup()
    {
        _db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await SeedModelliEmail.Esegui(_db);
        return new GestioneModelliEmail(_db, Storage);
    }

    static TestoEmail Originale(string codice) => CatalogoEmail.Trova(codice)!.Originale;

    [Fact]
    public async Task Salva_ChiaveSconosciuta_NonValido_ConMessaggio()
    {
        var g = await Setup();
        var t = Originale("password-reset") with { Corpo = Originale("password-reset").Corpo + "<p>{{Nmoe}}</p>" };
        var e = await g.Salva("password-reset", new SalvaModelloRequest(t, true), "DOM\\u");
        Assert.Equal(EsitoCodice.NonValido, e.Codice);
        Assert.Contains("«Nmoe»", e.Messaggio);
    }

    [Fact]
    public async Task Salva_CorpoConScript_VieneSanificato()
    {
        var g = await Setup();
        var t = Originale("password-reset") with { Corpo = Originale("password-reset").Corpo + "<script>alert(1)</script>" };
        Assert.True((await g.Salva("password-reset", new SalvaModelloRequest(t, true), "DOM\\u")).Ok);
        Assert.DoesNotContain("script", (await _db.ModelliEmail.FindAsync("password-reset"))!.Corpo);
    }

    [Fact]
    public async Task Salva_Valido_AggiornaModificatoDaEIl()
    {
        var g = await Setup();
        var t = Originale("password-reset") with { Oggetto = "Nuovo oggetto" };
        Assert.True((await g.Salva("password-reset", new SalvaModelloRequest(t, false), "DOM\\u")).Ok);
        var m = (await _db.ModelliEmail.FindAsync("password-reset"))!;
        Assert.Equal("Nuovo oggetto", m.Oggetto);
        Assert.False(m.Attivo);
        Assert.Equal("DOM\\u", m.ModificatoDa);
        Assert.NotNull(m.ModificatoIl);
    }

    [Fact]
    public async Task Salva_CodiceSconosciuto_NonTrovato()
    {
        var g = await Setup();
        Assert.Equal(EsitoCodice.NonTrovato, (await g.Salva("boh", new SalvaModelloRequest(Originale("password-reset"), true), "u")).Codice);
    }

    [Fact]
    public async Task Ripristina_RiportaLOriginale_EElencoModificato()
    {
        var g = await Setup();
        await g.Salva("password-reset", new SalvaModelloRequest(Originale("password-reset") with { Oggetto = "X" }, true), "u");
        Assert.True((await g.Elenco()).Single(r => r.Codice == "password-reset").Modificato);
        Assert.False((await g.Elenco()).Single(r => r.Codice == "account-attivazione").Modificato);

        Assert.True((await g.Ripristina("password-reset", "u")).Ok);
        Assert.Equal(Originale("password-reset").Oggetto, (await _db.ModelliEmail.FindAsync("password-reset"))!.Oggetto);
        Assert.False((await g.Elenco()).Single(r => r.Codice == "password-reset").Modificato);
    }

    [Fact]
    public async Task Dettaglio_HaCampiETesto()
    {
        var g = await Setup();
        var d = (await g.Dettaglio("preistruttoria-autologin"))!;
        Assert.Contains(d.Campi, c => c.Chiave == "Link.Preistruttoria" && c.Obbligatorio && c.Tipo == TipoCampo.Link);
        Assert.Equal(Originale("preistruttoria-autologin").Oggetto, d.Testo.Oggetto);
        Assert.Null(await g.Dettaglio("boh"));
    }

    [Fact]
    public async Task CaricaAllegato_Oltre10MB_NonValido()
    {
        var g = await Setup();
        var e = await g.CaricaAllegato("acquisto-conferma", "grande.pdf", "application/pdf", new MemoryStream(), 10L * 1024 * 1024 + 1, "u");
        Assert.Equal(EsitoCodice.NonValido, e.Codice);
        Assert.Contains("10 MB", e.Messaggio);
    }

    [Fact]
    public async Task CaricaAllegato_PoiElimina_FileEDbPuliti()
    {
        var g = await Setup();
        var e = await g.CaricaAllegato("acquisto-conferma", "cgs.pdf", "application/pdf", new MemoryStream([1, 2, 3]), 3, "u");
        Assert.True(e.Ok);
        var a = await _db.ModelliEmailAllegati.SingleAsync();
        Assert.Equal(e.Id, a.Id);
        Assert.True(Storage.Esiste(a.Percorso, 3));
        Assert.StartsWith(Path.Combine("modelli-email", "acquisto-conferma"), a.Percorso);

        await using (var s = await g.ApriAllegato("acquisto-conferma", a.Id)) Assert.NotNull(s.Stream);

        Assert.True((await g.EliminaAllegato("acquisto-conferma", a.Id)).Ok);
        Assert.Empty(await _db.ModelliEmailAllegati.ToListAsync());
        Assert.False(Storage.Esiste(a.Percorso, 3));
    }
}
