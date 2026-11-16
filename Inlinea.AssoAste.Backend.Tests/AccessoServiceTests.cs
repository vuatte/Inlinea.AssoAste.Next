using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace Inlinea.AssoAste.Backend.Tests;

public class AccessoServiceTests
{
    class OrologioFinto : TimeProvider
    {
        DateTimeOffset _ora = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _ora;
        public void Avanza(TimeSpan t) => _ora += t;
    }

    static (AssoAsteDbContext db, AccessoService svc, OrologioFinto clock) Setup(params string[] bootstrap)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(
            bootstrap.Select((a, i) => new KeyValuePair<string, string?>($"Auth:BootstrapAdmins:{i}", a))).Build();
        var clock = new OrologioFinto();
        return (db, new AccessoService(db, new MemoryCache(new MemoryCacheOptions()), cfg, clock), clock);
    }

    class NomiFinti(Func<string, string?> risposta) : INomeResolver
    {
        public int Chiamate;
        public string? Risolvi(string account) { Chiamate++; return risposta(account); }
    }

    static (AssoAsteDbContext db, AccessoService svc, OrologioFinto clock) SetupConNomi(INomeResolver nomi)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        var clock = new OrologioFinto();
        return (db, new AccessoService(db, new MemoryCache(new MemoryCacheOptions()), new ConfigurationBuilder().Build(), clock, nomi), clock);
    }

    [Fact]
    public async Task PrimoAccesso_SalvaIlNomeDaActiveDirectory()
    {
        var (db, svc, _) = SetupConNomi(new NomiFinti(_ => "  Mario Rossi "));
        var a = await svc.RisolviAsync(@"DOM\mario", default);
        Assert.Equal("Mario Rossi", a!.Nome);
        Assert.Equal("Mario Rossi", Assert.Single(db.UtentiApp).NomeVisualizzato);
    }

    [Fact]
    public async Task AdSenzaNome_RipiegaSuAccount()
    {
        var (db, svc, _) = SetupConNomi(new NomiFinti(_ => null));
        var a = await svc.RisolviAsync(@"DOM\mario", default);
        Assert.Equal(@"DOM\mario", a!.Nome);
    }

    [Fact]
    public async Task AdNonRaggiungibile_LoginRiesce_NomeResta_Nullo()
    {
        var (db, svc, _) = SetupConNomi(new NomiFinti(_ => throw new InvalidOperationException("directory non raggiungibile")));
        var a = await svc.RisolviAsync(@"DOM\mario", default);
        Assert.NotNull(a);
        Assert.Null(a.Nome);
        Assert.Null(Assert.Single(db.UtentiApp).NomeVisualizzato);
    }

    [Fact]
    public async Task UtenteEsistenteSenzaNome_Viene_Completato_UnaSolaVolta()
    {
        var nomi = new NomiFinti(_ => "Anna Bianchi");
        var (db, svc, clock) = SetupConNomi(nomi);
        var u = new UtenteApp { Account = @"DOM\anna" };
        u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = Ruolo.UserId });
        db.UtentiApp.Add(u);
        await db.SaveChangesAsync();

        Assert.Equal("Anna Bianchi", (await svc.RisolviAsync(@"DOM\anna", default))!.Nome);
        clock.Avanza(TimeSpan.FromMinutes(5)); // scade la cache: il nome e' gia' salvato, la directory non va richiesta di nuovo
        Assert.Equal("Anna Bianchi", (await svc.RisolviAsync(@"DOM\anna", default))!.Nome);
        Assert.Equal(1, nomi.Chiamate);
    }

    [Fact]
    public async Task NomeLungo_Viene_Troncato_A_200()
    {
        var (_, svc, _) = SetupConNomi(new NomiFinti(_ => new string('x', 300)));
        Assert.Equal(200, (await svc.RisolviAsync(@"DOM\mario", default))!.Nome!.Length);
    }

    [Fact]
    public async Task PrimoAccesso_CreaUtenteConRuoloUser()
    {
        var (db, svc, _) = Setup();
        var a = await svc.RisolviAsync(@"DOM\mario", default);
        Assert.NotNull(a);
        Assert.Equal(["User"], a.Ruoli);
        Assert.Equal(Permessi.PerUtente.OrderBy(x => x), a.Permessi.OrderBy(x => x));
        var u = Assert.Single(db.UtentiApp);
        Assert.Equal(@"DOM\mario", u.Account);
        Assert.NotNull(u.UltimoAccesso);
    }

    [Fact]
    public async Task BootstrapAdmin_RiceveSempreAdmin()
    {
        var (db, svc, _) = Setup(@"DOM\boss");
        var u = new UtenteApp { Account = @"DOM\boss" };
        u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = Ruolo.UserId });
        db.UtentiApp.Add(u);
        await db.SaveChangesAsync();

        var a = await svc.RisolviAsync(@"dom\BOSS", default);
        Assert.Contains("Admin", a!.Ruoli);
        Assert.Contains(Permessi.AccessiGestisci, a.Permessi);
    }

    [Fact]
    public async Task AccountMaiuscoleMinuscole_StessaRiga()
    {
        var (db, svc, clock) = Setup();
        await svc.RisolviAsync(@"dominio\Mario", default);
        clock.Avanza(TimeSpan.FromMinutes(5));
        await svc.RisolviAsync(@"DOMINIO\mario", default);
        Assert.Single(db.UtentiApp);
    }

    [Fact]
    public async Task UtenteDisattivato_RisolviRitornaNull()
    {
        var (db, svc, _) = Setup();
        db.UtentiApp.Add(new UtenteApp { Account = @"DOM\off", Attivo = false });
        await db.SaveChangesAsync();
        Assert.Null(await svc.RisolviAsync(@"DOM\off", default));
    }

    [Fact]
    public async Task Permessi_SonoUnioneDeiRuoli()
    {
        var (db, svc, _) = Setup();
        var extra = new Ruolo { Nome = "Extra" };
        extra.Permessi.Add(new RuoloPermesso { RuoloId = extra.Id, Permesso = Permessi.AccessiGestisci });
        var u = new UtenteApp { Account = @"DOM\x" };
        u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = Ruolo.UserId });
        u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = extra.Id });
        db.AddRange(extra, u);
        await db.SaveChangesAsync();

        var a = await svc.RisolviAsync(@"DOM\x", default);
        Assert.Equal(Permessi.PerUtente.Append(Permessi.AccessiGestisci).OrderBy(x => x), a!.Permessi.OrderBy(x => x));
        Assert.Equal(["Extra", "User"], a.Ruoli.OrderBy(x => x));
    }

    [Fact]
    public async Task Cache_Entro60Secondi_NonRileggeIlDb()
    {
        var (db, svc, clock) = Setup();
        await svc.RisolviAsync(@"DOM\c", default);
        db.RuoliPermessi.Add(new RuoloPermesso { RuoloId = Ruolo.UserId, Permesso = "nuovo.permesso" });
        await db.SaveChangesAsync();

        clock.Avanza(TimeSpan.FromSeconds(30));
        Assert.DoesNotContain("nuovo.permesso", (await svc.RisolviAsync(@"DOM\c", default))!.Permessi);
        clock.Avanza(TimeSpan.FromSeconds(31));
        Assert.Contains("nuovo.permesso", (await svc.RisolviAsync(@"DOM\c", default))!.Permessi);
    }

    class ServizioFinto(Accesso? a) : IAccessoService
    {
        public Task<Accesso?> RisolviAsync(string account, CancellationToken ct) => Task.FromResult(a);
    }

    [Fact]
    public async Task Handler_SenzaNome_Nega()
    {
        var accesso = new Accesso(Guid.NewGuid(), "x", null, new HashSet<string>(), new HashSet<string> { Permessi.RicercheVisualizza });
        var handler = new PermessoHandler(new ServizioFinto(accesso));
        var req = new PermessoRequirement(Permessi.RicercheVisualizza);
        var serviceToken = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "sito")], "Bearer"));
        var ctx = new AuthorizationHandlerContext([req], serviceToken, null);
        await handler.HandleAsync(ctx);
        Assert.False(ctx.HasSucceeded);

        var utente = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, @"DOM\x")], "Bearer"));
        var ctx2 = new AuthorizationHandlerContext([req], utente, null);
        await handler.HandleAsync(ctx2);
        Assert.True(ctx2.HasSucceeded);
    }

    static ClaimsPrincipal Utente() => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, @"DOM\x")], "Bearer"));

    static async Task<bool> Autorizza(Accesso? a, string permesso)
    {
        var req = new PermessoRequirement(permesso);
        var ctx = new AuthorizationHandlerContext([req], Utente(), null);
        await new PermessoHandler(new ServizioFinto(a)).HandleAsync(ctx);
        return ctx.HasSucceeded;
    }

    static Accesso ConPermessi(params string[] p) => new(Guid.NewGuid(), "x", null, new HashSet<string>(), p.ToHashSet());

    [Fact] public async Task Handler_UtenteDisattivato_Nega() => Assert.False(await Autorizza(null, Permessi.RicercheVisualizza));
    [Fact] public async Task Handler_PermessoAssente_Nega() => Assert.False(await Autorizza(ConPermessi(Permessi.RicercheSimula), Permessi.RicercheVisualizza));
    [Fact] public async Task Handler_PermessoPresente_Autorizza() => Assert.True(await Autorizza(ConPermessi(Permessi.RicercheVisualizza), Permessi.RicercheVisualizza));

    [Fact]
    public void AddPermessi_RegistraUnaPolicyPerOgniPermesso()
    {
        var sp = new Microsoft.Extensions.DependencyInjection.ServiceCollection().AddPermessi().BuildServiceProvider();
        var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthorizationOptions>>().Value;
        foreach (var p in Permessi.Tutti)
            Assert.Equal(p, Assert.IsType<PermessoRequirement>(Assert.Single(o.GetPolicy(p)!.Requirements)).Permesso);
    }

    [Fact]
    public async Task UtenteDisattivato_VisibileSoloDopo60Secondi()
    {
        var (db, svc, clock) = Setup();
        Assert.NotNull(await svc.RisolviAsync(@"DOM\d", default));
        db.UtentiApp.Single().Attivo = false;
        await db.SaveChangesAsync();

        clock.Avanza(TimeSpan.FromSeconds(30));
        Assert.NotNull(await svc.RisolviAsync(@"DOM\d", default));
        clock.Avanza(TimeSpan.FromSeconds(31));
        Assert.Null(await svc.RisolviAsync(@"DOM\d", default));
    }

    // Simula la richiesta perdente: prima del suo SaveChanges l'altra richiesta ha gia' creato la riga (conflitto sull'indice univoco).
    class ConflittoInterceptor(Func<Task> altraRichiesta) : SaveChangesInterceptor
    {
        bool _fatto;
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e, InterceptionResult<int> r, CancellationToken ct = default)
        {
            if (_fatto) return r;
            _fatto = true;
            await altraRichiesta();
            throw new DbUpdateException("conflitto simulato");
        }
    }

    [Fact]
    public async Task PrimoAccessoConcorrente_ConflittoRileggeUtenteEsistente()
    {
        var nome = Guid.NewGuid().ToString();
        var root = new Microsoft.EntityFrameworkCore.Storage.InMemoryDatabaseRoot();
        AssoAsteDbContext Ctx(params IInterceptor[] i) =>
            new(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(nome, root).AddInterceptors(i).Options);
        using (var init = Ctx()) init.Database.EnsureCreated();

        var cfg = new ConfigurationBuilder().Build();
        using var db = Ctx(new ConflittoInterceptor(async () =>
        {
            using var altro = Ctx();
            await new AccessoService(altro, new MemoryCache(new MemoryCacheOptions()), cfg, new OrologioFinto()).RisolviAsync(@"DOM\Race", default);
        }));
        var svc = new AccessoService(db, new MemoryCache(new MemoryCacheOptions()), cfg, new OrologioFinto());

        var a = await svc.RisolviAsync(@"dom\race", default);
        Assert.NotNull(a);
        Assert.Equal(@"DOM\Race", a.Account);
        Assert.Equal(["User"], a.Ruoli);
        using var verifica = Ctx();
        Assert.Single(verifica.UtentiApp);
    }
}
