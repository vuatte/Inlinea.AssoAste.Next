using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Acquisto;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class AcquistoTests
{
    static readonly Guid LegacyA = Guid.NewGuid();
    internal static readonly Prodotto A = new() { Nome = "A", Prezzo = 100, AliquotaIva = 22, RichiedeBollo = true, LegacyCrmId = LegacyA };
    internal static readonly Prodotto B = new() { Nome = "B", Prezzo = 50, AliquotaIva = 22 };
    internal static readonly Prodotto Bollo = new() { Nome = "Bollo Digitale", Prezzo = 16, AliquotaIva = 0, BolloDigitale = true };
    static readonly Prodotto Spento = new() { Nome = "Spento", Prezzo = 10, Attivo = false };

    internal static AssoAsteDbContext Db()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Stati.AddRange(new StatoIncident { Id = 1, Codice = "Creata", Nome = "Creata" },
            new StatoIncident { Id = 2, Codice = "InAttesaAttivazione", Nome = "In attesa di attivazione" });
        // Copie: ogni test ha il suo DB, le entità tracciate non si possono condividere.
        foreach (var p in new[] { A, B, Bollo, Spento })
            db.Prodotti.Add(new Prodotto
            {
                Id = p.Id, Nome = p.Nome, Prezzo = p.Prezzo, AliquotaIva = p.AliquotaIva, Attivo = p.Attivo,
                RichiedeBollo = p.RichiedeBollo, BolloDigitale = p.BolloDigitale, LegacyCrmId = p.LegacyCrmId,
            });
        db.SaveChanges();
        return db;
    }

    internal static AcquistoRequest R(List<Guid> prodotti, string email = "mario@x.it", string? cognomeFatturazione = "Rossi") =>
        new(email, "Mario", "Rossi", "3330000000", new DatiFatturazione { Nome = "Mario", Cognome = cognomeFatturazione, CodiceFiscale = "RSSMRA80A01H501U" },
            MetodoPagamento.Bonifico, 806350000, null, null, "123", "2026", "1", null, null, null, null, prodotti);

    [Fact]
    public async Task Crea_ContattoNuovo_RichiestaRigheEBolloInUnSoloSalvataggio()
    {
        using var db = Db();
        var r = await new AcquistoService(db).Crea(R([A.Id, B.Id]));

        var c = Assert.Single(db.Contatti);
        Assert.Equal(r.ContattoId, c.Id);
        Assert.Equal("mario@x.it", c.Email);
        var i = await db.Incidenti.Include(x => x.Righe).SingleAsync();
        Assert.Equal(r.IncidentId, i.Id);
        Assert.Equal(2, i.StatoId);
        Assert.Equal("A, B", i.Titolo);
        Assert.Equal(MetodoPagamento.Bonifico, i.PreferenzaPagamento);
        Assert.Null(i.MetodoPagamento);
        Assert.Equal(StatoPagamento.DaPagare, i.StatoPagamento);
        Assert.Equal("RSSMRA80A01H501U", i.Fatturazione!.CodiceFiscale);
        var righe = i.Righe.OrderByDescending(x => x.Prezzo).ToList();
        Assert.Equal(["A", "B", "Bollo Digitale"], righe.Select(x => x.Nome));
        Assert.Equal([100m, 50m, 16m], righe.Select(x => x.Prezzo));
        Assert.Equal([22m, 22m, 0m], righe.Select(x => x.AliquotaIva));
        Assert.All(righe, x => Assert.Equal(1, x.Quantita));
        var a = Assert.Single(db.Attivita);
        Assert.Equal(TipoAttivita.CambioStato, a.Tipo);
        Assert.Equal("Creata -> In attesa di attivazione", a.Oggetto);
    }

    [Fact]
    public async Task Crea_DalloStaff_AssegnataAChiLaInserisceNelloStessoSalvataggio()
    {
        using var db = Db();
        var r = await new AcquistoService(db).Crea(R([B.Id]), staff: @"DOM\anna");

        Assert.Equal(@"DOM\anna", Assert.Single(db.IncidentAssegnatari.Where(x => x.IncidentId == r.IncidentId)).Account);
        var a = Assert.Single(db.Attivita);
        Assert.Equal(@"DOM\anna", a.Autore);
        Assert.Equal("Inserita dallo staff", a.Corpo);
    }

    [Fact]
    public async Task Crea_ConContattoScelto_UsaQuelloAncheSeUnAltroHaLaStessaEmail()
    {
        using var db = Db();
        var preferito = new Contatto { Email = "mario@x.it", AnagraficaGlobalId = Guid.NewGuid() };
        var scelto = new Contatto { Email = "mario@x.it" };
        db.Contatti.AddRange(preferito, scelto);
        db.SaveChanges();

        var r = await new AcquistoService(db).Crea(R([B.Id]), staff: @"DOM\anna", contattoId: scelto.Id);

        Assert.Equal(scelto.Id, r.ContattoId);
        await Assert.ThrowsAsync<AcquistoNonValidoException>(() => new AcquistoService(db).Crea(R([B.Id]), contattoId: Guid.NewGuid()));
    }

    [Fact]
    public async Task Crea_ContattoEsistente_EmailDiversaPerMaiuscole_RiusaSenzaSovrascrivere()
    {
        using var db = Db();
        var esistente = new Contatto { Email = "mario@x.it", Cognome = "Rossi" };
        db.Contatti.Add(esistente);
        db.SaveChanges();

        var r = await new AcquistoService(db).Crea(R([B.Id], email: " Mario@X.it ", cognomeFatturazione: "Bianchi"));

        Assert.Equal(esistente.Id, Assert.Single(db.Contatti).Id);
        Assert.Equal(esistente.Id, r.ContattoId);
        Assert.Equal("Rossi", esistente.Cognome);
        Assert.Equal("Bianchi", (await db.Incidenti.SingleAsync()).Fatturazione!.Cognome);
    }

    [Fact]
    public async Task Crea_ProdottoNonValido_NonSalvaNulla()
    {
        using var db = Db();
        await Assert.ThrowsAsync<AcquistoNonValidoException>(() => new AcquistoService(db).Crea(R([A.Id, Spento.Id])));
        Assert.Empty(db.Contatti);
        Assert.Empty(db.Incidenti);
        Assert.Empty(db.IncidentRighe);
        Assert.Empty(db.Attivita);
    }

    [Fact]
    public async Task Crea_IdLegacyEBolloDalClient_RisoltiEBolloNonDuplicato()
    {
        using var db = Db();
        await new AcquistoService(db).Crea(R([LegacyA, Bollo.Id]));
        Assert.Equal(["A", "Bollo Digitale"], db.IncidentRighe.OrderByDescending(x => x.Prezzo).Select(x => x.Nome));
    }

    [Fact]
    public async Task Crea_SenzaProdottoCheRichiedeBollo_NessunBollo()
    {
        using var db = Db();
        await new AcquistoService(db).Crea(R([B.Id]));
        Assert.Equal(["B"], db.IncidentRighe.Select(x => x.Nome));
    }

    [Theory]
    [InlineData("non-una-email")]
    [InlineData("  ")]
    public async Task Crea_EmailNonValida_Rifiutato(string email)
    {
        using var db = Db();
        await Assert.ThrowsAsync<AcquistoNonValidoException>(() => new AcquistoService(db).Crea(R([B.Id], email: email)));
    }

    [Fact]
    public async Task Crea_SenzaProdotti_Rifiutato()
    {
        using var db = Db();
        await Assert.ThrowsAsync<AcquistoNonValidoException>(() => new AcquistoService(db).Crea(R([])));
    }

    [Fact]
    public async Task Crea_BolloDisattivatoNelCarrello_Ignorato()
    {
        using var db = Db();
        var vecchio = new Prodotto { Nome = "Bollo vecchio", Prezzo = 2, AliquotaIva = 0, BolloDigitale = true, Attivo = false };
        db.Prodotti.Add(vecchio);
        db.SaveChanges();
        await new AcquistoService(db).Crea(R([A.Id, vecchio.Id]));
        Assert.Equal(["A", "Bollo Digitale"], db.IncidentRighe.OrderByDescending(x => x.Prezzo).Select(x => x.Nome));
    }

    [Fact]
    public async Task Crea_ContattiDoppi_PreferisceQuelloCollegatoAlSito()
    {
        using var db = Db();
        // Inserito per primo: senza un ordinamento esplicito il provider restituisce un altro contatto.
        var collegato = new Contatto { Email = "mario@x.it", AnagraficaGlobalId = Guid.NewGuid() };
        db.Contatti.Add(collegato);
        for (var k = 1; k <= 5; k++) db.Contatti.Add(new Contatto { Email = "MARIO@x.it" });
        db.SaveChanges();
        var r = await new AcquistoService(db).Crea(R([B.Id]));
        Assert.Equal(collegato.Id, r.ContattoId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(5)]
    public async Task Crea_PreferenzaPagamentoMancanteONonValida_Rifiutato(int? preferenza)
    {
        using var db = Db();
        var r = R([B.Id]) with { PreferenzaPagamento = (MetodoPagamento?)preferenza };
        await Assert.ThrowsAsync<AcquistoNonValidoException>(() => new AcquistoService(db).Crea(r));
    }

    [Fact]
    public async Task Crea_TitoloLungo_TroncatoA500()
    {
        using var db = Db();
        var lunghi = Enumerable.Range(0, 8).Select(k => new Prodotto { Nome = $"{k} " + new string('x', 100), Prezzo = 1 }).ToList();
        db.Prodotti.AddRange(lunghi);
        db.SaveChanges();
        await new AcquistoService(db).Crea(R(lunghi.Select(p => p.Id).ToList()));
        Assert.Equal(500, (await db.Incidenti.SingleAsync()).Titolo!.Length);
    }
}
