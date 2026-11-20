using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Inlinea.AssoAste.Backend.Tests.AccountSito;

public class TokenAccessoTests
{
    class Orologio : TimeProvider
    {
        public DateTimeOffset Ora = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Ora;
    }

    static (AssoAsteDbContext Db, TokenAccessoService Svc, Orologio Clock) Prepara()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var clock = new Orologio();
        return (db, new TokenAccessoService(db, clock), clock);
    }

    [Fact]
    public void Durata_PerScopo()
    {
        Assert.Equal(TimeSpan.FromMinutes(15), TokenAccessoService.Durata(ScopoToken.MagicLink));
        Assert.Equal(TimeSpan.FromDays(7), TokenAccessoService.Durata(ScopoToken.Attivazione));
        Assert.Equal(TimeSpan.FromHours(1), TokenAccessoService.Durata(ScopoToken.Reset));
    }

    [Fact]
    public async Task Emetti_InDbSoloHash()
    {
        var (db, svc, _) = Prepara();
        var t = await svc.Emetti(5, ScopoToken.MagicLink, default);
        var riga = await db.TokenAccesso.SingleAsync();
        Assert.Equal(32, riga.HashToken.Length);
        Assert.NotEqual(System.Buffers.Text.Base64Url.DecodeFromChars(t), riga.HashToken);
    }

    [Fact]
    public async Task Consuma_DueVolte_LaSecondaNull()
    {
        var (_, svc, _) = Prepara();
        var t = await svc.Emetti(5, ScopoToken.Reset, default);
        Assert.Equal(5, await svc.Consuma(t, ScopoToken.Reset, default));
        Assert.Null(await svc.Consuma(t, ScopoToken.Reset, default));
    }

    [Fact]
    public async Task Consuma_ScopoSbagliato_Null()
    {
        var (_, svc, _) = Prepara();
        var t = await svc.Emetti(5, ScopoToken.Reset, default);
        Assert.Null(await svc.Consuma(t, ScopoToken.MagicLink, default));
        Assert.Equal(5, await svc.Consuma(t, ScopoToken.Reset, default));
    }

    [Theory]
    [InlineData(ScopoToken.MagicLink)]
    [InlineData(ScopoToken.Attivazione)]
    [InlineData(ScopoToken.Reset)]
    public async Task Consuma_Scaduto_Null(ScopoToken scopo)
    {
        var (_, svc, clock) = Prepara();
        var t = await svc.Emetti(5, scopo, default);
        clock.Ora = clock.Ora + TokenAccessoService.Durata(scopo) + TimeSpan.FromSeconds(1);
        Assert.Null(await svc.Consuma(t, scopo, default));
    }

    [Fact]
    public async Task Emetti_InvalidaIlPrecedenteDelloStessoScopo()
    {
        var (_, svc, _) = Prepara();
        var primo = await svc.Emetti(5, ScopoToken.Reset, default);
        var altroScopo = await svc.Emetti(5, ScopoToken.MagicLink, default);
        var altroUtente = await svc.Emetti(6, ScopoToken.Reset, default);
        var secondo = await svc.Emetti(5, ScopoToken.Reset, default);
        Assert.Null(await svc.Consuma(primo, ScopoToken.Reset, default));
        Assert.Equal(5, await svc.Consuma(altroScopo, ScopoToken.MagicLink, default));
        Assert.Equal(6, await svc.Consuma(altroUtente, ScopoToken.Reset, default));
        Assert.Equal(5, await svc.Consuma(secondo, ScopoToken.Reset, default));
    }

    [Fact]
    public async Task InvalidaTutti_NessunTokenUsabile()
    {
        var (_, svc, _) = Prepara();
        var a = await svc.Emetti(5, ScopoToken.Reset, default);
        var b = await svc.Emetti(5, ScopoToken.MagicLink, default);
        var c = await svc.Emetti(6, ScopoToken.Reset, default);
        await svc.InvalidaTutti(5, default);
        Assert.Null(await svc.Consuma(a, ScopoToken.Reset, default));
        Assert.Null(await svc.Consuma(b, ScopoToken.MagicLink, default));
        Assert.Equal(6, await svc.Consuma(c, ScopoToken.Reset, default));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("non base64url!!")]
    [InlineData("abc")]
    [InlineData("+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/+/")]
    public async Task Consuma_TokenMalformato_Null(string token)
    {
        var (_, svc, _) = Prepara();
        await svc.Emetti(5, ScopoToken.Reset, default);
        Assert.Null(await svc.Consuma(token, ScopoToken.Reset, default));
    }

    [Fact]
    public async Task EmessiDal_ContaGliEmessi()
    {
        var (_, svc, clock) = Prepara();
        await svc.Emetti(5, ScopoToken.MagicLink, default);
        await svc.Emetti(5, ScopoToken.MagicLink, default);
        await svc.Emetti(6, ScopoToken.MagicLink, default);
        Assert.Equal(2, await svc.EmessiDal(5, clock.Ora.UtcDateTime.AddMinutes(-15), default));
        Assert.Equal(0, await svc.EmessiDal(5, clock.Ora.UtcDateTime.AddSeconds(1), default));
    }

    [Fact]
    public async Task Consuma_ScadeIlUguale_Null()
    {
        var (_, svc, clock) = Prepara();
        var t = await svc.Emetti(5, ScopoToken.Reset, default);
        clock.Ora += TokenAccessoService.Durata(ScopoToken.Reset);
        Assert.Null(await svc.Consuma(t, ScopoToken.Reset, default));
    }

    // Interleaving deterministico: il secondo contesto ha gia' letto il token valido quando il primo lo consuma, poi salva.
    class ConsumaPrima(Func<Task> altro) : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        bool fatto;
        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData e, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> r, CancellationToken ct = default)
        {
            if (!fatto) { fatto = true; await altro(); }
            return r;
        }
    }

    [Fact]
    public async Task Consuma_ConcorrenteStessoToken_SoloUnoRiesce()
    {
        var nome = Guid.NewGuid().ToString();
        var clock = new Orologio();
        var db1 = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(nome).Options);
        var s1 = new TokenAccessoService(db1, clock);
        var t = await s1.Emetti(5, ScopoToken.Reset, default);
        int? primo = null;
        var db2 = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(nome)
            .AddInterceptors(new ConsumaPrima(async () => primo = await s1.Consuma(t, ScopoToken.Reset, default))).Options);
        var s2 = new TokenAccessoService(db2, clock);
        Assert.Null(await s2.Consuma(t, ScopoToken.Reset, default));
        Assert.Equal(5, primo);
    }

    [Fact]
    public async Task Consuma_InConflitto_NonStaccaLeAltreEntita()
    {
        var nome = Guid.NewGuid().ToString();
        var clock = new Orologio();
        var db1 = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(nome).Options);
        var s1 = new TokenAccessoService(db1, clock);
        db1.AnagraficheLegacy.Add(new Backend.Features.RicercheSalvate.AnagraficaLegacy { Id = 5, Username = "mario" });
        await db1.SaveChangesAsync();
        var t = await s1.Emetti(5, ScopoToken.Reset, default);
        var db2 = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(nome)
            .AddInterceptors(new ConsumaPrima(async () => await s1.Consuma(t, ScopoToken.Reset, default))).Options);
        var u = await db2.AnagraficheLegacy.SingleAsync();
        u.Username = "modificato";
        Assert.Null(await new TokenAccessoService(db2, clock).Consuma(t, ScopoToken.Reset, default));
        Assert.Equal(EntityState.Modified, db2.Entry(u).State);
        Assert.Empty(db2.ChangeTracker.Entries<TokenAccesso>());
    }
}
