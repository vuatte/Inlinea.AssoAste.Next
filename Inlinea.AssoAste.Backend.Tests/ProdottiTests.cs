using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Prodotti;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class ProdottiTests
{
    static ProdottoRequest R(string? nome = "Analisi", int? tipo = 806350000, decimal prezzo = 250m, decimal iva = 22m) => new(nome, tipo, prezzo, iva, true);

    [Fact]
    public void Valida_RichiestaCorretta_NessunErrore()
    {
        Assert.Null(ProdottiEndpoints.Valida(R()));
        Assert.Null(ProdottiEndpoints.Valida(R(tipo: null, prezzo: 16m, iva: 0m))); // bollo: senza famiglia, esente
    }

    [Theory]
    [InlineData(" ", 806350000, 10, 22)]
    [InlineData("Analisi", 806350000, -1, 22)]
    [InlineData("Analisi", 806350000, 10, 101)]
    [InlineData("Analisi", 806350000, 10, -1)]
    [InlineData("Analisi", 123, 10, 22)]
    public void Valida_DatiNonValidi_Errore(string nome, int tipo, double prezzo, double iva) =>
        Assert.NotNull(ProdottiEndpoints.Valida(R(nome, tipo, (decimal)prezzo, (decimal)iva)));

    [Fact]
    public void Valida_NomeTroppoLungo_Errore() => Assert.NotNull(ProdottiEndpoints.Valida(R(new string('x', 201))));

    // Catalogo dell'esempio: A 10 €, B 20 €, bundle C 25 € invece di 30.
    static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), D = Guid.NewGuid();

    static AssoAsteDbContext Catalogo()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Prodotti.AddRange(
            new Prodotto { Id = A, Nome = "A", Prezzo = 10 }, new Prodotto { Id = B, Nome = "B", Prezzo = 20 },
            new Prodotto { Id = C, Nome = "C", Prezzo = 25 }, new Prodotto { Id = D, Nome = "D", Prezzo = 5 });
        db.SaveChanges();
        return db;
    }

    static List<ComponenteRequest> L(params (Guid Id, int Q)[] c) => c.Select(x => new ComponenteRequest(x.Id, x.Q)).ToList();

    [Fact]
    public async Task Componenti_SostituiscePreservandoQuelliRimasti()
    {
        using var db = Catalogo();
        Assert.Null(await ProdottiEndpoints.ApplicaComponenti(db, C, L((A, 1), (B, 1)), default));
        await db.SaveChangesAsync();
        var idA = (await db.ProdottiComponenti.SingleAsync(c => c.ComponenteId == A)).Id;

        Assert.Null(await ProdottiEndpoints.ApplicaComponenti(db, C, L((A, 3), (D, 1)), default));
        await db.SaveChangesAsync();
        var finali = await db.ProdottiComponenti.Where(c => c.BundleId == C).ToListAsync();
        Assert.Equal([A, D], finali.Select(c => c.ComponenteId).OrderBy(x => x == A ? 0 : 1));
        Assert.Equal((idA, 3), finali.Where(c => c.ComponenteId == A).Select(c => (c.Id, c.Quantita)).Single());

        Assert.Null(await ProdottiEndpoints.ApplicaComponenti(db, C, null, default)); // null = invariati
        Assert.Null(await ProdottiEndpoints.ApplicaComponenti(db, C, [], default)); // vuota = non più bundle
        await db.SaveChangesAsync();
        Assert.Empty(db.ProdottiComponenti);
    }

    static readonly Guid X = Guid.NewGuid(), Y = Guid.NewGuid();

    static AssoAsteDbContext CatalogoConDestinatari()
    {
        var db = Catalogo();
        db.DestinatariStaff.AddRange(new DestinatarioStaff { Id = X, Nome = "X", Email = "x@a.it" }, new DestinatarioStaff { Id = Y, Nome = "Y", Email = "y@a.it", Attivo = false });
        db.SaveChanges();
        return db;
    }

    static Task<List<Guid>> Collegati(AssoAsteDbContext db) =>
        db.ProdottiDestinatariStaff.Where(x => x.ProdottoId == A).Select(x => x.DestinatarioStaffId).OrderBy(x => x).ToListAsync();

    [Fact]
    public async Task Destinatari_SostituisceLaLista()
    {
        using var db = CatalogoConDestinatari();
        Assert.Null(await ProdottiEndpoints.ApplicaDestinatari(db, A, [X, Y], default));
        await db.SaveChangesAsync();
        Assert.Equal(new[] { X, Y }.Order(), await Collegati(db));

        Assert.Null(await ProdottiEndpoints.ApplicaDestinatari(db, A, [Y], default));
        await db.SaveChangesAsync();
        Assert.Equal([Y], await Collegati(db));

        Assert.Null(await ProdottiEndpoints.ApplicaDestinatari(db, A, null, default)); // null = invariati
        await db.SaveChangesAsync();
        Assert.Equal([Y], await Collegati(db));

        Assert.Null(await ProdottiEndpoints.ApplicaDestinatari(db, A, [], default)); // vuota = nessuno
        await db.SaveChangesAsync();
        Assert.Empty(await Collegati(db));
    }

    [Fact]
    public async Task Destinatari_IdInesistente_ErroreECollegamentiInvariati()
    {
        using var db = CatalogoConDestinatari();
        Assert.Null(await ProdottiEndpoints.ApplicaDestinatari(db, A, [X], default));
        await db.SaveChangesAsync();

        Assert.NotNull(await ProdottiEndpoints.ApplicaDestinatari(db, A, [X, Guid.NewGuid()], default));
        await db.SaveChangesAsync();
        Assert.Equal([X], await Collegati(db));
    }

    [Fact]
    public async Task Componenti_RegoleRispettate()
    {
        using var db = Catalogo();
        Assert.NotNull(await ProdottiEndpoints.ApplicaComponenti(db, C, L((C, 1)), default));                  // sé stesso
        Assert.NotNull(await ProdottiEndpoints.ApplicaComponenti(db, C, L((A, 1), (A, 2)), default));          // duplicato
        Assert.NotNull(await ProdottiEndpoints.ApplicaComponenti(db, C, L((A, 0)), default));                  // quantità
        Assert.NotNull(await ProdottiEndpoints.ApplicaComponenti(db, C, L((Guid.NewGuid(), 1)), default));     // inesistente

        Assert.Null(await ProdottiEndpoints.ApplicaComponenti(db, C, L((A, 1), (B, 1)), default));
        await db.SaveChangesAsync();
        Assert.NotNull(await ProdottiEndpoints.ApplicaComponenti(db, D, L((C, 1)), default));                  // bundle dentro bundle
        Assert.NotNull(await ProdottiEndpoints.ApplicaComponenti(db, A, L((D, 1)), default));                  // componente che diventa bundle
    }

    [Fact]
    public async Task Salva_DueProdottiBolloAttivi_Rifiutato()
    {
        using var db = Catalogo();
        var bollo = await db.Prodotti.FindAsync(D);
        bollo!.BolloDigitale = true;
        await db.SaveChangesAsync();
        var nuovo = R("Bollo 2", null, 16m, 0m) with { BolloDigitale = true };
        Assert.Equal("Esiste già un prodotto Bollo Digitale attivo.", await ProdottiEndpoints.ValidaBollo(db, Guid.NewGuid(), nuovo, default));
        Assert.Null(await ProdottiEndpoints.ValidaBollo(db, D, nuovo, default));                                  // modifica dello stesso
        Assert.Null(await ProdottiEndpoints.ValidaBollo(db, Guid.NewGuid(), nuovo with { Attivo = false }, default)); // disattivo
    }
}
