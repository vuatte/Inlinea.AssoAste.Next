using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Acquisto;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Notifiche;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public sealed class NotificaStaffTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-notifica-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    sealed class Trasporto : IEmailTrasporto
    {
        public List<MessaggioEmail> Inviati { get; } = [];
        public Exception? Errore { get; set; }
        public Task Invia(MessaggioEmail m, CancellationToken ct)
        {
            if (Errore is not null) throw Errore;
            Inviati.Add(m);
            return Task.CompletedTask;
        }
    }

    sealed class Ambiente : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    readonly Trasporto _t = new();
    static readonly IConfiguration Cfg = new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Acquisto:UrlBackOffice"] = "https://bo.example/" }).Build();
    static ClaimsPrincipal Utente => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, @"DOM\operatore")], "Bearer"));

    async Task<(AssoAsteDbContext Db, EmailService Email, Guid Incident, Guid Comm, Guid Vendite, Guid Vecchio)> Setup()
    {
        var db = AcquistoTests.Db();
        await SeedModelliEmail.Esegui(db);
        var email = new EmailService(db, _t, new FileSystemAllegatoStorage(_radice),
            Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false } }), new Ambiente());
        var r = await new AcquistoService(db).Crea(AcquistoTests.R([AcquistoTests.A.Id]));
        var comm = db.DestinatariStaff.Add(new DestinatarioStaff { Nome = "Commerciale", Email = "comm@x.it" }).Entity;
        var vendite = db.DestinatariStaff.Add(new DestinatarioStaff { Nome = "Vendite", Email = "vendite@x.it" }).Entity;
        var vecchio = db.DestinatariStaff.Add(new DestinatarioStaff { Nome = "Vecchio", Email = "vecchio@x.it", Attivo = false }).Entity;
        db.ProdottiDestinatariStaff.Add(new ProdottoDestinatarioStaff { ProdottoId = AcquistoTests.A.Id, DestinatarioStaffId = comm.Id });
        await db.SaveChangesAsync();
        return (db, email, r.IncidentId, comm.Id, vendite.Id, vecchio.Id);
    }

    static T Valore<T>(IResult r) where T : class => Assert.IsType<Ok<T>>(r).Value!;

    [Fact]
    public async Task Get_PrecompilaEPreselezionaIDestinatariDeiPacchetti()
    {
        var (db, email, id, _, _, _) = await Setup();
        var j = Valore<NotificaStaffScheda>(await NotificaStaffEndpoints.Leggi(id, Utente, db, email, Cfg, default));
        var ticket = Inlinea.AssoAste.Backend.Features.Richieste.RichiesteContract.TicketNumber(await db.Incidenti.SingleAsync());
        Assert.Contains(ticket, j.Oggetto);
        Assert.Contains("Mario", j.Corpo);
        Assert.DoesNotContain("{{", j.Corpo);
        Assert.True(j.Attivo);
        Assert.Equal(["comm@x.it", "vendite@x.it"], j.Destinatari.Select(x => x.Email));
        Assert.Equal([true, false], j.Destinatari.Select(x => x.Preselezionato));
    }

    [Fact]
    public async Task Post_InviaAgliSceltiEScriveInTimeline()
    {
        var (db, email, id, _, vendite, _) = await Setup();
        var res = await NotificaStaffEndpoints.Invia(id, new([vendite], "Ciao staff", "<p>Corpo</p>"), Utente, db, email, Cfg, default);
        Assert.Equal(["vendite@x.it"], Valore<NotificaStaffEsito>(res).Destinatari);
        var m = Assert.Single(_t.Inviati).Email;
        Assert.Equal(["vendite@x.it"], m.A);
        Assert.Equal("Ciao staff", m.Oggetto);
        var a = await db.Attivita.SingleAsync(x => x.Tipo == TipoAttivita.Email);
        Assert.Equal(@"DOM\operatore", a.Autore);
    }

    [Fact]
    public async Task Post_DestinatarioDisattivatoOInesistente_400SenzaInvio()
    {
        var (db, email, id, _, _, vecchio) = await Setup();
        foreach (var ids in new[] { new List<Guid> { vecchio }, [Guid.NewGuid()] })
            Assert.IsType<BadRequest<NotificaStaffErrore>>(await NotificaStaffEndpoints.Invia(id, new(ids, "O", "<p>c</p>"), Utente, db, email, Cfg, default));
        Assert.Empty(_t.Inviati);
    }

    [Fact]
    public async Task Post_NessunDestinatarioOOggettoVuoto_400()
    {
        var (db, email, id, comm, _, _) = await Setup();
        Assert.IsType<BadRequest<NotificaStaffErrore>>(await NotificaStaffEndpoints.Invia(id, new([], "O", "c"), Utente, db, email, Cfg, default));
        Assert.IsType<BadRequest<NotificaStaffErrore>>(await NotificaStaffEndpoints.Invia(id, new(null, "O", "c"), Utente, db, email, Cfg, default));
        Assert.IsType<BadRequest<NotificaStaffErrore>>(await NotificaStaffEndpoints.Invia(id, new([comm], " ", "c"), Utente, db, email, Cfg, default));
        Assert.IsType<BadRequest<NotificaStaffErrore>>(await NotificaStaffEndpoints.Invia(id, new([comm], new string('x', 501), "c"), Utente, db, email, Cfg, default));
        Assert.Empty(_t.Inviati);
    }

    [Fact]
    public async Task Post_CorpoConScript_Ripulito()
    {
        var (db, email, id, comm, _, _) = await Setup();
        await NotificaStaffEndpoints.Invia(id, new([comm], "O", "<p>ok</p><script>x()</script><p onclick=\"y()\">b</p>"), Utente, db, email, Cfg, default);
        var h = Assert.Single(_t.Inviati).Email.Html;
        Assert.DoesNotContain("<script", h);
        Assert.DoesNotContain("onclick", h);
    }

    [Fact]
    public async Task ModelloDisattivato_GetAttivoFalse_Post400()
    {
        var (db, email, id, comm, _, _) = await Setup();
        (await db.ModelliEmail.SingleAsync(m => m.Codice == "richiesta-notifica-staff")).Attivo = false;
        await db.SaveChangesAsync();
        Assert.False(Valore<NotificaStaffScheda>(await NotificaStaffEndpoints.Leggi(id, Utente, db, email, Cfg, default)).Attivo);
        Assert.IsType<BadRequest<NotificaStaffErrore>>(await NotificaStaffEndpoints.Invia(id, new([comm], "O", "c"), Utente, db, email, Cfg, default));
        Assert.Empty(_t.Inviati);
    }

    [Fact]
    public async Task Post_ModelloConAltroDestinatario_InviaSoloAgliScelti()
    {
        var (db, email, id, _, vendite, _) = await Setup();
        (await db.ModelliEmail.SingleAsync(m => m.Codice == "richiesta-notifica-staff")).A = "altro@x.it";
        await db.SaveChangesAsync();
        await NotificaStaffEndpoints.Invia(id, new([vendite], "O", "c"), Utente, db, email, Cfg, default);
        Assert.Equal(["vendite@x.it"], Assert.Single(_t.Inviati).Email.A);
    }

    [Fact]
    public async Task ErroreDiTrasporto_502()
    {
        var (db, email, id, comm, _, _) = await Setup();
        _t.Errore = new IOException("smtp giù");
        var r = await NotificaStaffEndpoints.Invia(id, new([comm], "O", "c"), Utente, db, email, Cfg, default);
        Assert.Equal(502, Assert.IsAssignableFrom<IStatusCodeHttpResult>(r).StatusCode);
    }

    [Fact]
    public async Task RichiestaInesistente_404()
    {
        var (db, email, _, comm, _, _) = await Setup();
        Assert.IsType<NotFound>(await NotificaStaffEndpoints.Leggi(Guid.NewGuid(), Utente, db, email, Cfg, default));
        Assert.IsType<NotFound>(await NotificaStaffEndpoints.Invia(Guid.NewGuid(), new([comm], "O", "c"), Utente, db, email, Cfg, default));
    }
}
