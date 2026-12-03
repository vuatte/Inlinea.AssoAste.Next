using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Impostazioni;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public sealed class PraticheSitoPagamentoTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-pagsito-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    sealed class Trasporto : IEmailTrasporto { public Task Invia(MessaggioEmail m, CancellationToken ct) => Task.CompletedTask; }
    sealed class Ambiente : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    sealed class DocuSignMuto : IDocuSign
    {
        public Task<string> CreaBusta(BustaDaInviare b, CancellationToken ct) => throw new NotSupportedException();
        public Task RimandaEmail(string envelopeId, CancellationToken ct) => throw new NotSupportedException();
        public Task Annulla(string envelopeId, string motivo, CancellationToken ct) => throw new NotSupportedException();
        public string? Ritorno;
        public Task<string> UrlFirma(string envelopeId, FirmatarioBusta f, string returnUrl, CancellationToken ct) { Ritorno = returnUrl; return Task.FromResult("https://docusign.test/x"); }
        public Task<byte[]> ScaricaFirmato(string envelopeId, CancellationToken ct) => throw new NotSupportedException();
    }

    async Task<(PraticheSitoService Svc, AssoAsteDbContext Db, int Utente, DocuSignMuto Ds)> Setup(Action<Incident> imposta)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        await SeedModelliEmail.Esegui(db);
        var storage = new FileSystemAllegatoStorage(_radice);
        var ds = new DocuSignMuto();
        var email = new EmailService(db, new Trasporto(), storage, Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false } }), new Ambiente());
        var ass = new AssegnazioneService(db);
        var sito = Options.Create(new AccountSitoOptions { UrlBase = "https://sito.test/" });
        var contratto = new ContrattoService(db, email, new IncidentStateService(db, ass), ass, new Ambiente(), storage, ds, new StripeNonUsato(),
            Options.Create(new StripeOptions { UrlPagamento = "https://backend.test/paga/" }), new ImpostazioniService(db), sito, new ConfigurationBuilder().Build(), NullLogger<ContrattoService>.Instance);
        var c = new Contatto { Nome = "Ada", Cognome = "Rossi", Email = "ada@example.com" };
        db.Add(c);
        var u = new AnagraficaLegacy { Username = "ada@example.com", Email = "ada@example.com", Cognome = "Rossi", Attivo = true, ContactId = c.Id };
        db.AnagraficheLegacy.Add(u);
        var i = new Incident { ContattoId = c.Id, StatoId = 2, Numero = 1, CreatoIl = DateTime.UtcNow, Titolo = "R", DocuSignEnvelopeId = "env-1" };
        imposta(i);
        db.Incidenti.Add(i);
        await db.SaveChangesAsync();
        return (new PraticheSitoService(db, storage, contratto, ds, sito, NullLogger<PraticheSitoService>.Instance), db, u.Id, ds);
    }

    [Fact]
    public async Task Elenco_CartaLinkFirmataConCodice_UrlPagamento()
    {
        var (svc, _, u, _) = await Setup(i => { i.Contratto = StatoContratto.Firmato; i.MetodoPagamento = MetodoPagamento.CartaLink; i.CodicePagamento = "abc123"; });
        Assert.Equal("https://backend.test/paga/abc123", Assert.Single(await svc.Elenco(u, default)).UrlPagamento);
    }

    [Fact]
    public async Task Elenco_Bonifico_SenzaUrlPagamento()
    {
        var (svc, _, u, _) = await Setup(i => { i.Contratto = StatoContratto.Firmato; i.MetodoPagamento = MetodoPagamento.Bonifico; i.CodicePagamento = "abc123"; });
        Assert.Null(Assert.Single(await svc.Elenco(u, default)).UrlPagamento);
    }

    [Fact]
    public async Task Elenco_Pagata_SenzaUrlPagamento()
    {
        var (svc, _, u, _) = await Setup(i => { i.Contratto = StatoContratto.Firmato; i.MetodoPagamento = MetodoPagamento.CartaLink; i.CodicePagamento = "abc123"; i.StatoPagamento = StatoPagamento.Pagato; });
        Assert.Null(Assert.Single(await svc.Elenco(u, default)).UrlPagamento);
    }

    [Fact]
    public async Task UrlFirma_ReturnUrlConPratica()
    {
        var (svc, db, u, ds) = await Setup(i => i.Contratto = StatoContratto.Inviato);
        var id = (await db.Incidenti.SingleAsync()).Id;
        await svc.UrlFirma(u, id, default);
        Assert.Equal($"https://sito.test/contrattofirmato?pratica={id}", ds.Ritorno);
    }
}
