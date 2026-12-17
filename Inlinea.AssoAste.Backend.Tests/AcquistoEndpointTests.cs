using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Acquisto;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public sealed class AcquistoEndpointTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-acquisto-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    sealed class TrasportoFinto : IEmailTrasporto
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

    readonly TrasportoFinto _trasporto = new();

    async Task<(AssoAsteDbContext, EmailService)> Setup()
    {
        var db = AcquistoTests.Db();
        await SeedModelliEmail.Esegui(db);
        var email = new EmailService(db, _trasporto, new FileSystemAllegatoStorage(_radice),
            Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false } }), new Ambiente());
        return (db, email);
    }

    static IConfiguration Cfg() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Acquisto:UrlBackOffice"] = "https://bo.example/" }).Build();

    static void Collega(AssoAsteDbContext db, Guid prodottoId, string indirizzo)
    {
        var d = db.DestinatariStaff.FirstOrDefault(x => x.Email == indirizzo) ?? db.DestinatariStaff.Add(new DestinatarioStaff { Nome = indirizzo, Email = indirizzo }).Entity;
        db.ProdottiDestinatariStaff.Add(new ProdottoDestinatarioStaff { ProdottoId = prodottoId, DestinatarioStaffId = d.Id });
        db.SaveChanges();
    }

    [Fact]
    public async Task Endpoint_DuePacchettiDestinatariDiversi_DueEmailStaff()
    {
        var (db, email) = await Setup();
        Collega(db, AcquistoTests.A.Id, "a@assoaste.it");
        Collega(db, AcquistoTests.B.Id, "b@assoaste.it");
        await AcquistoEndpoints.CreaAsync(AcquistoTests.R([AcquistoTests.A.Id, AcquistoTests.B.Id]), new AcquistoService(db), db, email, Cfg(), default);

        Assert.Equal(3, _trasporto.Inviati.Count);
        var a = Assert.Single(_trasporto.Inviati, m => m.Email.A.SequenceEqual(["a@assoaste.it"])).Email.Html;
        var b = Assert.Single(_trasporto.Inviati, m => m.Email.A.SequenceEqual(["b@assoaste.it"])).Email.Html;
        Assert.Contains(">A<", a); Assert.DoesNotContain(">B<", a);
        Assert.Contains(">B<", b); Assert.DoesNotContain(">A<", b);
    }

    [Fact]
    public async Task Endpoint_Creato_InviaConfermaENotificaStaff()
    {
        var (db, email) = await Setup();
        Collega(db, AcquistoTests.B.Id, "staff@assoaste.it");
        var res = await AcquistoEndpoints.CreaAsync(AcquistoTests.R([AcquistoTests.B.Id]), new AcquistoService(db), db, email, Cfg(), default);

        var creato = Assert.IsType<Created<AcquistoCreato>>(res);
        Assert.Equal($"/api/incident/{creato.Value!.IncidentId}", creato.Location);
        Assert.Equal(2, _trasporto.Inviati.Count);
        Assert.Contains(_trasporto.Inviati, m => m.Email.A.SequenceEqual(["mario@x.it"]));
        var staff = Assert.Single(_trasporto.Inviati, m => m.Email.A.SequenceEqual(["staff@assoaste.it"]));
        Assert.Contains($"https://bo.example/#/richieste/{creato.Value.IncidentId}", staff.Email.Html);
        Assert.Equal(2, db.Attivita.Count(a => a.Tipo == TipoAttivita.Email));
    }

    [Fact]
    public async Task Endpoint_SenzaDestinatariStaff_NonUsaGliIndirizziDiEsempio()
    {
        var (db, email) = await Setup();
        var res = await AcquistoEndpoints.CreaAsync(AcquistoTests.R([AcquistoTests.B.Id]), new AcquistoService(db), db, email, Cfg(), default);

        Assert.IsType<Created<AcquistoCreato>>(res);
        var m = Assert.Single(_trasporto.Inviati);
        Assert.Equal(["mario@x.it"], m.Email.A);
        Assert.Contains(db.Attivita, a => a.Oggetto == "Notifica allo staff non inviata");
    }

    [Fact]
    public async Task Endpoint_ErroreEmail_RichiestaCreataComunque()
    {
        var (db, email) = await Setup();
        Collega(db, AcquistoTests.B.Id, "staff@assoaste.it");
        _trasporto.Errore = new InvalidOperationException("SMTP giù");
        var res = await AcquistoEndpoints.CreaAsync(AcquistoTests.R([AcquistoTests.B.Id]), new AcquistoService(db), db, email, Cfg(), default);

        Assert.IsType<Created<AcquistoCreato>>(res);
        Assert.Equal(1, db.Incidenti.Count());
        Assert.Contains(db.Attivita, a => a.Oggetto == "Invio email non riuscito");
    }

    [Fact]
    public async Task Endpoint_RichiestaNonValida_400()
    {
        var (db, email) = await Setup();
        var res = await AcquistoEndpoints.CreaAsync(AcquistoTests.R([]), new AcquistoService(db), db, email, Cfg(), default);

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsAssignableFrom<IStatusCodeHttpResult>(res).StatusCode);
        Assert.Empty(_trasporto.Inviati);
    }
}
