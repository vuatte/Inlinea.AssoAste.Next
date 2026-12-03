using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests.Email;

public sealed class EmailServiceTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-email-" + Guid.NewGuid().ToString("N"));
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

    sealed class Ambiente(string nome) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nome;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    readonly TrasportoFinto _trasporto = new();
    AssoAsteDbContext _db = null!;

    async Task<EmailService> Setup(string ambiente = "Production", TestOptions? test = null, string? ccnGenerale = null)
    {
        _db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await SeedModelliEmail.Esegui(_db);
        var opzioni = new EmailOptions { Test = test ?? new TestOptions { Attivo = false }, CcnGenerale = ccnGenerale };
        return new EmailService(_db, _trasporto, new FileSystemAllegatoStorage(_radice), Options.Create(opzioni), new Ambiente(ambiente));
    }

    static ContestoEmail Ctx(Dictionary<string, string?> v, Guid? incidentId = null, string? autore = null) =>
        new(v, new Dictionary<string, IReadOnlyList<RigaElenco>>(), incidentId, null, autore);

    static Dictionary<string, string?> Autologin(string email = "cliente@example.com") =>
        new() { ["Cliente.Email"] = email, ["Link.Preistruttoria"] = "https://e.it/p" };

    [Fact]
    public async Task Seed_CreaI20_EUnSecondoGiroNonTocca()
    {
        await Setup();
        Assert.Equal(20, await _db.ModelliEmail.CountAsync());
        var m = await _db.ModelliEmail.FindAsync("password-reset");
        m!.Oggetto = "Cambiato";
        await _db.SaveChangesAsync();
        Assert.Equal(0, await SeedModelliEmail.Esegui(_db));
        Assert.Equal("Cambiato", (await _db.ModelliEmail.FindAsync("password-reset"))!.Oggetto);
    }

    [Fact]
    public async Task Invia_Disattivato_NonInvia_EAvvisa()
    {
        var svc = await Setup();
        (await _db.ModelliEmail.FindAsync("preistruttoria-autologin"))!.Attivo = false;
        await _db.SaveChangesAsync();
        var esito = await svc.Invia("preistruttoria-autologin", Ctx(Autologin()));
        Assert.False(esito.Inviata);
        Assert.Contains("disattivato", esito.Avviso);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task Invia_FuoriProduzioneSenzaConfig_Dirotta()
    {
        var svc = await Setup("Development", new TestOptions { A = "test@x.it" }, ccnGenerale: "ccn@x.it");
        await svc.Invia("acquisto-conferma", Ctx(new() { ["Cliente.Email"] = "cliente@example.com" }));
        var e = Assert.Single(_trasporto.Inviati).Email;
        Assert.Equal(["test@x.it"], e.A);
        Assert.Empty(e.Ccn);
    }

    [Fact]
    public async Task Invia_FuoriProduzione_TestAVuoto_Lancia()
    {
        var svc = await Setup("Development", new TestOptions());
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.Invia("preistruttoria-autologin", Ctx(Autologin())));
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task Invia_DirottamentoConIncludiReali_TieneAncheIReali()
    {
        var svc = await Setup("Development", new TestOptions { A = "test@x.it", IncludiReali = true });
        await svc.Invia("preistruttoria-autologin", Ctx(Autologin()));
        Assert.Equal(["test@x.it", "cliente@example.com"], Assert.Single(_trasporto.Inviati).Email.A);
    }

    [Fact]
    public async Task Invia_ProduzioneSenzaDirottamento_UsaReali_ConCcnGenerale()
    {
        var svc = await Setup("Production", new TestOptions(), ccnGenerale: "ccn1@x.it; ccn2@x.it");
        await svc.Invia("acquisto-conferma", Ctx(new() { ["Cliente.Email"] = "cliente@example.com" }));
        var e = Assert.Single(_trasporto.Inviati).Email;
        Assert.Equal(["cliente@example.com"], e.A);
        Assert.Equal(["ccn1@x.it", "ccn2@x.it"], e.Ccn);
    }

    [Fact]
    public async Task Invia_UnaPerDestinatario_UnMessaggioPerIndirizzo()
    {
        var svc = await Setup();
        var incident = await Richiesta();
        await svc.Invia("preistruttoria-consulente", Ctx(new()
        {
            ["Consulente.Email"] = "a@x.it;b@x.it", ["Link.Allegati"] = "https://e.it/a",
        }, incident.Id));
        Assert.Equal(2, _trasporto.Inviati.Count);
        Assert.All(_trasporto.Inviati, m => Assert.Single(m.Email.A));
        Assert.Single(await _db.Attivita.Where(a => a.IncidentId == incident.Id).ToListAsync());
    }

    [Fact]
    public async Task Invia_AllegatoDelModelloMancante_Lancia()
    {
        var svc = await Setup();
        _db.ModelliEmailAllegati.Add(new ModelloEmailAllegato
        {
            ModelloCodice = "preistruttoria-autologin", NomeFile = "condizioni.pdf", Percorso = Path.Combine("modelli-email", "x", "manca.pdf"),
        });
        await _db.SaveChangesAsync();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.Invia("preistruttoria-autologin", Ctx(Autologin())));
        Assert.Contains("condizioni.pdf", ex.Message);
        Assert.Contains("Attivazione servizio", ex.Message);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task Invia_ConIncident_RegistraAttivitaEmailInUscita_ConAllegati()
    {
        var svc = await Setup();
        var storage = new FileSystemAllegatoStorage(_radice);
        var rel = Path.Combine("modelli-email", "preistruttoria-autologin", "cgs.pdf");
        await storage.Sovrascrivi(rel, new MemoryStream([1, 2, 3]));
        _db.ModelliEmailAllegati.Add(new ModelloEmailAllegato { ModelloCodice = "preistruttoria-autologin", NomeFile = "cgs.pdf", Mime = "application/pdf", Dimensione = 3, Percorso = rel });
        await _db.SaveChangesAsync();
        var incident = await Richiesta();

        await svc.Invia("preistruttoria-autologin", Ctx(Autologin(), incident.Id, "DOM\\operatore"));

        var m = Assert.Single(_trasporto.Inviati);
        Assert.Equal("cgs.pdf", Assert.Single(m.Allegati).NomeFile);
        var a = await _db.Attivita.Include(x => x.Allegati).SingleAsync(x => x.IncidentId == incident.Id);
        Assert.Equal(TipoAttivita.Email, a.Tipo);
        Assert.Equal(DirezioneAttivita.Uscita, a.Direzione);
        Assert.Equal(OrigineAttivita.Sistema, a.Origine);
        Assert.Equal("DOM\\operatore", a.Autore);
        Assert.Equal("Attivazione del servizio – Documentazione richiesta", a.Oggetto);
        Assert.StartsWith(m.Email.Html, a.Corpo);
        Assert.Contains("cliente@example.com", a.Corpo);
        var all = Assert.Single(a.Allegati);
        Assert.True(storage.Esiste(all.Percorso, 3));
    }

    [Fact]
    public async Task Invia_ErroreTrasporto_RegistraAttivitaSistema_ERilancia()
    {
        var svc = await Setup();
        var incident = await Richiesta();
        _trasporto.Errore = new IOException("server giù");
        await Assert.ThrowsAsync<IOException>(() => svc.Invia("preistruttoria-autologin", Ctx(Autologin(), incident.Id)));
        var a = await _db.Attivita.SingleAsync(x => x.IncidentId == incident.Id);
        Assert.Equal(TipoAttivita.Sistema, a.Tipo);
        Assert.Equal("Invio email non riuscito", a.Oggetto);
        Assert.Contains("server giù", a.Corpo);
    }

    [Fact]
    public async Task InviaProva_SoloIndirizzoScelto_PrefissoProva_NessunaAttivita()
    {
        var svc = await Setup();
        var incident = await Richiesta();
        await svc.InviaProva("preistruttoria-consulente", null, Ctx(new() { ["Consulente.Email"] = "a@x.it;b@x.it", ["Link.Allegati"] = "https://e.it" }, incident.Id), "io@assoaste.it");
        var e = Assert.Single(_trasporto.Inviati).Email;
        Assert.Equal(["io@assoaste.it"], e.A);
        Assert.StartsWith("[PROVA] ", e.Oggetto);
        Assert.Empty(await _db.Attivita.ToListAsync());
    }

    [Fact]
    public async Task Anteprima_UsaLaBozzaNonSalvata()
    {
        var svc = await Setup();
        var bozza = EmailService.TestoDa((await _db.ModelliEmail.FindAsync("password-reset"))!) with { Oggetto = "Bozza" };
        var e = await svc.Anteprima("password-reset", bozza, Ctx(new() { ["Utente.Email"] = "u@x.it", ["Link.Reset"] = "https://e.it" }));
        Assert.Equal("Bozza", e.Oggetto);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task Componi_DocusignBusta_TestoSemplice()
    {
        var svc = await Setup();
        var e = await svc.Componi("docusign-busta", Ctx(new()
        {
            ["Cliente.Email"] = "c@x.it", ["Cliente.Nome"] = "Mario", ["Cliente.Cognome"] = "Rossi", ["Richiesta.Ticket"] = "CAS-02066-A1B2C3",
        }));
        Assert.Equal("Modulo Ordine CAS-02066-A1B2C3", e.Oggetto);
        Assert.StartsWith("Gentile Mario Rossi,", e.Testo);
        Assert.DoesNotContain("<", e.Testo);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task Invia_CodiceSconosciuto_Lancia()
    {
        var svc = await Setup();
        await Assert.ThrowsAsync<ArgumentException>(() => svc.Invia("boh", ContestoEmail.Vuoto));
    }

    async Task<Incident> Richiesta()
    {
        var c = new Contatto { Nome = "Mario", Cognome = "Rossi", Email = "cliente@example.com" };
        var i = new Incident { ContattoId = c.Id, Contatto = c, TicketNumberCrm = "CAS-02066-A1B2C3" };
        _db.Contatti.Add(c);
        _db.Incidenti.Add(i);
        await _db.SaveChangesAsync();
        return i;
    }
}
