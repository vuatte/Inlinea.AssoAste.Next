using System.Security.Cryptography;
using System.Text;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests.AccountSito;

public class PasswordSitoTests
{
    class Orologio : TimeProvider
    {
        public DateTimeOffset Ora = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Ora;
    }

    static readonly DateTime DataLegacy = new(2025, 3, 1, 9, 0, 0);

    static (AssoAsteDbContext Db, PasswordSito Svc, Orologio Clock, AnagraficaLegacy U) Prepara(bool attivo = true, string password = "Città2024!")
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var u = new AnagraficaLegacy { Id = 5, Attivo = attivo, Username = "mario" };
        db.AnagraficheLegacy.Add(u);
        db.PasswordLegacy.Add(new AnagraficaPwdLegacy { IdAnagrafica = 5, Password = PasswordSito.HashLegacy(password), DataUltimoCambioPassword = DataLegacy });
        db.SaveChanges();
        var clock = new Orologio();
        return (db, new PasswordSito(db, clock), clock, u);
    }

    static async Task NonDistrutto(AssoAsteDbContext db, AnagraficaLegacy u)
    {
        var l = await db.PasswordLegacy.AsNoTracking().SingleAsync();
        Assert.Equal(PasswordSito.HashLegacy("Città2024!"), l.Password);
        Assert.Equal(DataLegacy, l.DataUltimoCambioPassword);
        Assert.True(u.Attivo);
    }

    [Fact]
    public void HashLegacy_ComeHashbytesSha512Varchar()
    {
        var reale = PasswordSito.HashLegacy("Città2024!"); // registra la code page 1252
        var atteso = Convert.ToHexString(SHA512.HashData(Encoding.GetEncoding(1252).GetBytes("Città2024!")));
        var utf8 = Convert.ToHexString(SHA512.HashData(Encoding.UTF8.GetBytes("Città2024!")));
        Assert.Equal(atteso, Convert.ToHexString(reale));
        Assert.NotEqual(utf8, Convert.ToHexString(reale));
    }

    [Fact]
    public async Task Verifica_HashLegacyCorretto_ConverteInPbkdf2()
    {
        var (db, svc, _, u) = Prepara();
        Assert.Equal(EsitoPassword.Ok, await svc.Verifica(u, "Città2024!", default));
        var c = await db.CredenzialiSito.SingleAsync();
        Assert.StartsWith("AQAAAA", c.Hash);
        Assert.Equal(DataLegacy, c.CambioLegacyIl);
        await NonDistrutto(db, u);
    }

    [Fact]
    public async Task Verifica_DopoConversione_UsaPbkdf2()
    {
        var (db, svc, _, u) = Prepara();
        await svc.Verifica(u, "Città2024!", default);
        // se non usasse PBKDF2 ma il legacy, cambiare il legacy non cambierebbe nulla: qui la data coincide, quindi vale PBKDF2
        var legacy = await db.PasswordLegacy.SingleAsync();
        legacy.Password = PasswordSito.HashLegacy("manomessa1");
        await db.SaveChangesAsync();
        Assert.Equal(EsitoPassword.Ok, await svc.Verifica(u, "Città2024!", default));
        Assert.Equal(EsitoPassword.Errata, await svc.Verifica(u, "manomessa1", default));
    }

    [Fact]
    public async Task Verifica_PasswordCambiataNelLegacyDopoConversione_TornaAlLegacy()
    {
        var (db, svc, _, u) = Prepara();
        await svc.Verifica(u, "Città2024!", default);
        var legacy = await db.PasswordLegacy.SingleAsync();
        legacy.Password = PasswordSito.HashLegacy("Nuova2025x");
        legacy.DataUltimoCambioPassword = DataLegacy.AddDays(10);
        await db.SaveChangesAsync();
        Assert.Equal(EsitoPassword.Errata, await svc.Verifica(u, "Città2024!", default));
        Assert.Equal(EsitoPassword.Ok, await svc.Verifica(u, "Nuova2025x", default));
        Assert.Equal(DataLegacy.AddDays(10), (await db.CredenzialiSito.SingleAsync()).CambioLegacyIl);
    }

    [Fact]
    public async Task Verifica_NonAttivo()
    {
        var (_, svc, _, u) = Prepara(attivo: false);
        Assert.Equal(EsitoPassword.NonAttivo, await svc.Verifica(u, "Città2024!", default));
    }

    [Fact]
    public async Task Verifica_DieciErrori_Bloccato15Minuti()
    {
        var (db, svc, clock, u) = Prepara();
        for (var i = 0; i < 10; i++) Assert.Equal(EsitoPassword.Errata, await svc.Verifica(u, "sbagliata1", default));
        Assert.Equal(EsitoPassword.Bloccato, await svc.Verifica(u, "Città2024!", default));
        clock.Ora = clock.Ora.AddMinutes(15);
        Assert.Equal(EsitoPassword.Ok, await svc.Verifica(u, "Città2024!", default));
        var c = await db.CredenzialiSito.SingleAsync();
        Assert.Equal(0, c.TentativiFalliti);
        Assert.Null(c.BloccatoFino);
        await NonDistrutto(db, u);
    }

    [Fact]
    public async Task Imposta_ScriveEntrambiGliHash_ECambiaStamp()
    {
        var (db, svc, _, u) = Prepara();
        await svc.Verifica(u, "Città2024!", default);
        var stamp = (await db.CredenzialiSito.SingleAsync()).Stamp;
        await svc.Imposta(u, "Nuova2025x", default);
        var c = await db.CredenzialiSito.SingleAsync();
        var l = await db.PasswordLegacy.SingleAsync();
        Assert.NotEqual(stamp, c.Stamp);
        Assert.Equal(PasswordSito.HashLegacy("Nuova2025x"), l.Password);
        Assert.Equal(l.DataUltimoCambioPassword, c.CambioLegacyIl);
        Assert.Equal(0, c.TentativiFalliti);
        Assert.Equal(EsitoPassword.Ok, await svc.Verifica(u, "Nuova2025x", default));
        Assert.True(u.Attivo);
    }

    [Theory]
    [InlineData("abc", false)]
    [InlineData("solelettere", false)]
    [InlineData("abcdefgh1", false)]
    [InlineData("abcdefgh12", true)]
    [InlineData("lunga12345", true)]
    [InlineData("password12😀", false)]
    public void Valida(string p, bool ok) => Assert.Equal(ok, PasswordSito.Valida(p) is null);

    [Fact]
    public void Valida_Oltre100Caratteri() => Assert.NotNull(PasswordSito.Valida(new string('a', 100) + "1"));

    [Fact]
    public async Task Imposta_DataLocaleTroncataAlSecondo_EPoiUsaPbkdf2()
    {
        var (db, svc, _, u) = Prepara();
        await svc.Imposta(u, "Nuova2025x", default);
        var c = await db.CredenzialiSito.SingleAsync();
        var l = await db.PasswordLegacy.SingleAsync();
        Assert.Equal(l.DataUltimoCambioPassword, c.CambioLegacyIl);
        Assert.Equal(0, c.CambioLegacyIl!.Value.Ticks % TimeSpan.TicksPerSecond);
        var hash = c.Hash;
        Assert.Equal(EsitoPassword.Ok, await svc.Verifica(u, "Nuova2025x", default));
        Assert.Equal(hash, (await db.CredenzialiSito.SingleAsync()).Hash);
    }

    [Fact]
    public async Task Verifica_BloccoScaduto_UnErroreNonRiblocca()
    {
        var (db, svc, clock, u) = Prepara();
        for (var i = 0; i < 10; i++) await svc.Verifica(u, "sbagliata1", default);
        clock.Ora = clock.Ora.AddMinutes(15);
        Assert.Equal(EsitoPassword.Errata, await svc.Verifica(u, "sbagliata1", default));
        var c = await db.CredenzialiSito.SingleAsync();
        Assert.Equal(1, c.TentativiFalliti);
        Assert.Null(c.BloccatoFino);
    }
}
