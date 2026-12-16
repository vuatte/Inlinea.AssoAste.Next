using System.Text;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Inlinea.AssoAste.Backend.Features.Impostazioni;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests.AccountSito;

public sealed class PraticheSitoTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-pratiche-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    sealed class TrasportoFinto : IEmailTrasporto
    {
        public Task Invia(MessaggioEmail m, CancellationToken ct) => Task.CompletedTask;
    }

    sealed class DocuSignMuto : IDocuSign
    {
        public Task<string> CreaBusta(BustaDaInviare b, CancellationToken ct) => throw new NotSupportedException();
        public Task RimandaEmail(string envelopeId, CancellationToken ct) => throw new NotSupportedException();
        public Task Annulla(string envelopeId, string motivo, CancellationToken ct) => throw new NotSupportedException();
        public List<(string Busta, FirmatarioBusta Firmatario, string ReturnUrl)> Url { get; } = [];
        public bool Errore { get; set; }
        public Task<string> UrlFirma(string envelopeId, FirmatarioBusta f, string returnUrl, CancellationToken ct)
        {
            if (Errore) throw new DocuSignException("giù");
            Url.Add((envelopeId, f, returnUrl));
            return Task.FromResult("https://docusign.test/firma/" + envelopeId);
        }
        public Task<byte[]> ScaricaFirmato(string envelopeId, CancellationToken ct) => throw new NotSupportedException();
    }

    sealed class Ambiente : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    AssoAsteDbContext _db = null!;
    FileSystemAllegatoStorage _storage = null!;
    readonly DocuSignMuto _docusign = new();
    PraticheSitoService _svc = null!;
    int _ada, _bruno, _senzaContatto;
    Guid _contattoAda, _contattoBruno;

    async Task Setup()
    {
        _db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _db.Database.EnsureCreated();
        await SeedModelliEmail.Esegui(_db);
        _storage = new FileSystemAllegatoStorage(_radice);
        var email = new EmailService(_db, new TrasportoFinto(), _storage, Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false } }), new Ambiente());
        var assegnazione = new AssegnazioneService(_db);
        var contratto = new ContrattoService(_db, email, new IncidentStateService(_db, assegnazione), assegnazione,
            new Ambiente(), _storage, _docusign, new StripeNonUsato(), Options.Create(new StripeOptions { UrlPagamento = "https://backend.test/paga/" }), new ImpostazioniService(_db), Options.Create(new AccountSitoOptions { UrlBase = "https://sito.test/" }), new ConfigurationBuilder().Build(), NullLogger<ContrattoService>.Instance);
        _svc = new PraticheSitoService(_db, _storage, contratto, _docusign, Options.Create(new AccountSitoOptions { UrlBase = "https://sito.test/" }), NullLogger<PraticheSitoService>.Instance);

        var ca = new Contatto { Nome = "Ada", Cognome = "Rossi", Email = "ada@example.com" };
        var cb = new Contatto { Nome = "Bruno", Cognome = "Verdi", Email = "bruno@example.com" };
        _db.AddRange(ca, cb);
        var ua = new AnagraficaLegacy { Username = "ada@example.com", Email = "ada@example.com", Cognome = "Rossi", Attivo = true, ContactId = ca.Id };
        var ub = new AnagraficaLegacy { Username = "bruno@example.com", Email = "bruno@example.com", Cognome = "Verdi", Attivo = true, ContactId = cb.Id };
        var uc = new AnagraficaLegacy { Username = "carla@example.com", Email = "carla@example.com", Cognome = "Bianchi", Attivo = true };
        _db.AnagraficheLegacy.AddRange(ua, ub, uc);
        await _db.SaveChangesAsync();
        (_ada, _bruno, _senzaContatto, _contattoAda, _contattoBruno) = (ua.Id, ub.Id, uc.Id, ca.Id, cb.Id);
    }

    async Task<Incident> Pratica(Guid contatto, long numero, DateTime creata, Action<Incident>? imposta = null)
    {
        var i = new Incident { ContattoId = contatto, StatoId = 2, Numero = numero, CreatoIl = creata, Titolo = "Richiesta " + numero };
        imposta?.Invoke(i);
        _db.Incidenti.Add(i);
        await _db.SaveChangesAsync();
        return i;
    }

    Incident Firmata(Incident i)
    {
        i.Contratto = StatoContratto.Firmato;
        i.MetodoPagamento = MetodoPagamento.Bonifico;
        return i;
    }

    async Task AllegaContratto(Incident i, string contenuto, DateTime data)
    {
        var nome = ContrattoService.NomeFile(i);
        var a = new Attivita { IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Data = data, Oggetto = "Contratto" };
        a.Allegati.Add(new AttivitaAllegato
        {
            AttivitaId = a.Id, NomeFile = nome, Mime = ContrattoService.MimePdf,
            Percorso = await _storage.Salva(RichiesteContract.TicketNumber(i), $"{data:HHmmss}-{nome}", new MemoryStream(Encoding.ASCII.GetBytes(contenuto))),
        });
        _db.Attivita.Add(a);
        await _db.SaveChangesAsync();
    }

    static Stream Pdf() => new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.4 contabile"));

    // ---- Firma ----

    static Incident Inviata(Incident i, string busta = "env-1")
    {
        i.Contratto = StatoContratto.Inviato;
        i.DocuSignEnvelopeId = busta;
        return i;
    }

    [Fact]
    public async Task UrlFirma_PraticaInviata_UrlDocuSign_ConRitornoAlSito()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => Inviata(x));
        Assert.Equal("https://docusign.test/firma/env-1", await _svc.UrlFirma(_ada, i.Id, default));
        var (busta, f, ritorno) = Assert.Single(_docusign.Url);
        Assert.Equal("env-1", busta);
        Assert.Equal(new FirmatarioBusta(_contattoAda, "Ada Rossi", "ada@example.com"), f);
        Assert.Equal($"https://sito.test/contrattofirmato?pratica={i.Id}", ritorno);
    }

    [Fact]
    public async Task UrlFirma_PraticaAltrui_Null()
    {
        await Setup();
        var i = await Pratica(_contattoBruno, 1, DateTime.UtcNow, x => Inviata(x));
        Assert.Null(await _svc.UrlFirma(_ada, i.Id, default));
        Assert.Empty(_docusign.Url);
    }

    [Theory]
    [InlineData(StatoContratto.Firmato, StatoPagamento.DaPagare)]
    [InlineData(StatoContratto.Inviato, StatoPagamento.Pagato)]
    [InlineData(null, StatoPagamento.DaPagare)]
    public async Task UrlFirma_GiaFirmataOPagata_Rifiutata(StatoContratto? contratto, StatoPagamento pagamento)
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Inviata(x); x.Contratto = contratto; x.StatoPagamento = pagamento; });
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.UrlFirma(_ada, i.Id, default));
        Assert.Empty(_docusign.Url);
    }

    // ---- Firma dal link nell'email (/firma/{codice}) ----

    const string NonDisponibile = "https://sito.test/pagamento?esito=firma-non-disponibile";

    [Fact]
    public async Task AvviaFirma_CodiceValido_UrlDocuSign_ConRitornoAlSito()
    {
        await Setup();
        var codice = ContrattoService.NuovoCodice();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Inviata(x); x.CodicePagamento = codice; });
        Assert.Equal("https://docusign.test/firma/env-1", await _svc.AvviaFirma(codice, default));
        var (busta, f, ritorno) = Assert.Single(_docusign.Url);
        Assert.Equal("env-1", busta);
        Assert.Equal(new FirmatarioBusta(_contattoAda, "Ada Rossi", "ada@example.com"), f);
        Assert.Equal($"https://sito.test/contrattofirmato?pratica={i.Id}", ritorno);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData(null)] // ben formato ma di nessuna pratica
    public async Task AvviaFirma_CodiceMalformatoOInesistente_NonDisponibile(string? codice)
    {
        await Setup();
        await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Inviata(x); x.CodicePagamento = ContrattoService.NuovoCodice(); });
        Assert.Equal(NonDisponibile, await _svc.AvviaFirma(codice ?? ContrattoService.NuovoCodice(), default));
        Assert.Empty(_docusign.Url);
    }

    [Theory]
    [InlineData("firmato")]
    [InlineData("pagato")]
    [InlineData("non-in-attesa")]
    [InlineData("busta-annullata")]
    public async Task AvviaFirma_PraticaNonFirmabile_NonDisponibile(string caso)
    {
        await Setup();
        var codice = ContrattoService.NuovoCodice();
        await Pratica(_contattoAda, 1, DateTime.UtcNow, x =>
        {
            Inviata(x);
            x.CodicePagamento = codice;
            switch (caso)
            {
                case "firmato": x.Contratto = StatoContratto.Firmato; break;
                case "pagato": x.StatoPagamento = StatoPagamento.Pagato; break;
                case "non-in-attesa": x.StatoId = 1; break;
                case "busta-annullata": x.Contratto = StatoContratto.Generato; x.DocuSignEnvelopeId = null; break;
            }
        });
        Assert.Equal(NonDisponibile, await _svc.AvviaFirma(codice, default));
        Assert.Empty(_docusign.Url);
    }

    [Fact]
    public async Task AvviaFirma_ClienteSenzaEmail_NonDisponibile()
    {
        await Setup();
        var codice = ContrattoService.NuovoCodice();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Inviata(x); x.CodicePagamento = codice; });
        (await _db.Contatti.SingleAsync(c => c.Id == _contattoAda)).Email = null;
        await _db.SaveChangesAsync();
        Assert.Equal(NonDisponibile, await _svc.AvviaFirma(codice, default));
        Assert.Empty(_docusign.Url);
    }

    [Fact]
    public async Task AvviaFirma_ErroreDocuSign_NonDisponibile()
    {
        await Setup();
        var codice = ContrattoService.NuovoCodice();
        await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Inviata(x); x.CodicePagamento = codice; });
        _docusign.Errore = true;
        Assert.Equal(NonDisponibile, await _svc.AvviaFirma(codice, default));
    }

    [Fact]
    public async Task Elenco_Firmabile_SoloInviataNonPagata()
    {
        await Setup();
        var ok = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => Inviata(x));
        var pagata = await Pratica(_contattoAda, 2, DateTime.UtcNow, x => { Inviata(x); x.StatoPagamento = StatoPagamento.Pagato; });
        var senzaBusta = await Pratica(_contattoAda, 3, DateTime.UtcNow, x => { x.Contratto = StatoContratto.Inviato; });
        var firmata = await Pratica(_contattoAda, 4, DateTime.UtcNow, x => Firmata(x));
        var e = (await _svc.Elenco(_ada, default)).ToDictionary(p => p.Id, p => p.Firmabile);
        Assert.Equal([true, false, false, false], [e[ok.Id], e[pagata.Id], e[senzaBusta.Id], e[firmata.Id]]);
    }

    [Fact]
    public async Task Firmabile_RichiestaNonInAttesa_FalseEUrlFirmaRifiutata()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Inviata(x); x.StatoId = 1; });
        Assert.False((await _svc.Elenco(_ada, default)).Single().Firmabile);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.UrlFirma(_ada, i.Id, default));
        Assert.Empty(_docusign.Url);
    }

    // ---- Elenco ----

    [Fact]
    public async Task Elenco_SoloPraticheDelContattoDellUtente_PiuRecentiPrima()
    {
        await Setup();
        await Pratica(_contattoAda, 1, new DateTime(2026, 1, 1));
        await Pratica(_contattoBruno, 2, new DateTime(2026, 2, 1));
        await Pratica(_contattoAda, 3, new DateTime(2026, 3, 1));
        var e = await _svc.Elenco(_ada, default);
        Assert.Equal(["Richiesta 3", "Richiesta 1"], e.Select(p => p.Prodotti.Single()));
        Assert.All(e, p => Assert.False(string.IsNullOrEmpty(p.Stato)));
    }

    [Fact]
    public async Task Elenco_UtenteSenzaContatto_Vuoto()
    {
        await Setup();
        await Pratica(_contattoAda, 1, DateTime.UtcNow);
        Assert.Empty(await _svc.Elenco(_senzaContatto, default));
    }

    [Fact]
    public async Task Elenco_UtenteInesistente_Vuoto()
    {
        await Setup();
        Assert.Empty(await _svc.Elenco(99999, default));
    }

    [Fact]
    public async Task Elenco_ProdottiDalleRighe_TitoloSeNessunaRiga()
    {
        await Setup();
        await Pratica(_contattoAda, 1, new DateTime(2026, 1, 1), i =>
        {
            i.Righe.Add(new IncidentRiga { IncidentId = i.Id, Nome = "Analisi" });
            i.Righe.Add(new IncidentRiga { IncidentId = i.Id, Nome = "Bollo" });
        });
        await Pratica(_contattoAda, 2, new DateTime(2026, 2, 1));
        var e = await _svc.Elenco(_ada, default);
        Assert.Equal(["Richiesta 2"], e[0].Prodotti);
        Assert.Equal(["Analisi", "Bollo"], e[1].Prodotti.Order());
    }

    [Theory]
    [InlineData(StatoContratto.Firmato, MetodoPagamento.Bonifico, StatoPagamento.DaPagare, true)]
    [InlineData(StatoContratto.Firmato, MetodoPagamento.Bonifico, StatoPagamento.ContabileRespinta, true)]
    [InlineData(StatoContratto.Firmato, MetodoPagamento.Bonifico, StatoPagamento.ContabileDaVerificare, false)]
    [InlineData(StatoContratto.Firmato, MetodoPagamento.Bonifico, StatoPagamento.Pagato, false)]
    [InlineData(StatoContratto.Firmato, MetodoPagamento.Carta, StatoPagamento.DaPagare, false)]
    [InlineData(StatoContratto.Inviato, MetodoPagamento.Bonifico, StatoPagamento.DaPagare, false)]
    public async Task Elenco_ContabileCaricabile_SoloFirmatoBonificoNonPagato(StatoContratto c, MetodoPagamento m, StatoPagamento p, bool atteso)
    {
        await Setup();
        await Pratica(_contattoAda, 1, DateTime.UtcNow, i => { i.Contratto = c; i.MetodoPagamento = m; i.StatoPagamento = p; });
        Assert.Equal(atteso, (await _svc.Elenco(_ada, default)).Single().ContabileCaricabile);
    }

    [Theory]
    [InlineData(6)] // Completata
    [InlineData(7)] // Annullata
    public async Task Elenco_PraticaChiusa_ContabileNonCaricabile(int statoFinale)
    {
        await Setup();
        await Pratica(_contattoAda, 1, DateTime.UtcNow, i => { Firmata(i); i.StatoId = statoFinale; });
        var p = (await _svc.Elenco(_ada, default)).Single();
        Assert.True(p.StatoFinale);
        Assert.False(p.ContabileCaricabile);
    }

    [Fact]
    public async Task Elenco_ContabileRespinta_MotivoDallaTimeline()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Firmata(x); x.StatoPagamento = StatoPagamento.ContabileRespinta; });
        _db.Attivita.AddRange(
            new Attivita { IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Data = new DateTime(2026, 1, 1), Oggetto = "Contabile del bonifico respinta", Corpo = "Importo errato" },
            new Attivita { IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Data = new DateTime(2026, 2, 1), Oggetto = "Contabile del bonifico respinta", Corpo = "Illeggibile" });
        await _db.SaveChangesAsync();
        var p = (await _svc.Elenco(_ada, default)).Single();
        Assert.Equal("Illeggibile", p.MotivoRespinta);
        Assert.Equal(StatoPagamento.ContabileRespinta, p.StatoPagamento);
    }

    [Fact]
    public async Task Elenco_ContrattoScaricabile_SoloConAllegatoDelContratto()
    {
        await Setup();
        var con = await Pratica(_contattoAda, 1, new DateTime(2026, 1, 1), x => Firmata(x));
        await Pratica(_contattoAda, 2, new DateTime(2026, 2, 1), x => Firmata(x));
        await AllegaContratto(con, "%PDF uno", new DateTime(2026, 1, 2));
        var e = await _svc.Elenco(_ada, default);
        Assert.False(e[0].ContrattoScaricabile);
        Assert.True(e[1].ContrattoScaricabile);
    }

    // ---- Contratto ----

    [Fact]
    public async Task Contratto_PraticaAltrui_Null()
    {
        await Setup();
        var i = await Pratica(_contattoBruno, 1, DateTime.UtcNow, x => Firmata(x));
        await AllegaContratto(i, "%PDF bruno", DateTime.UtcNow);
        Assert.Null(await _svc.Contratto(_ada, i.Id, default));
        var f = await _svc.Contratto(_bruno, i.Id, default);
        Assert.NotNull(f);
        await f.Contenuto.DisposeAsync();
    }

    [Fact]
    public async Task Contratto_SenzaAllegato_Null()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => Firmata(x));
        Assert.Null(await _svc.Contratto(_ada, i.Id, default));
    }

    [Fact]
    public async Task Contratto_RestituisceIlPdfPiuRecente()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => Firmata(x));
        await AllegaContratto(i, "%PDF primo", new DateTime(2026, 1, 1, 10, 0, 0));
        await AllegaContratto(i, "%PDF secondo", new DateTime(2026, 1, 2, 10, 0, 0));
        var f = await _svc.Contratto(_ada, i.Id, default);
        Assert.NotNull(f);
        await using var s = f.Contenuto;
        Assert.Equal("%PDF secondo", await new StreamReader(s).ReadToEndAsync());
        Assert.Equal(ContrattoService.MimePdf, f.Mime);
        Assert.Equal(ContrattoService.NomeFile(i), f.NomeFile);
    }

    // ---- Contabile ----

    [Fact]
    public async Task CaricaContabile_PraticaAltrui_FalseENessunaScrittura()
    {
        await Setup();
        var i = await Pratica(_contattoBruno, 1, DateTime.UtcNow, x => Firmata(x));
        var prima = await _db.Attivita.CountAsync();
        Assert.False(await _svc.CaricaContabile(_ada, i.Id, "c.pdf", Pdf(), 20, default));
        Assert.Equal(prima, await _db.Attivita.CountAsync());
        Assert.Equal(StatoPagamento.DaPagare, (await _db.Incidenti.AsNoTracking().SingleAsync(x => x.Id == i.Id)).StatoPagamento);
    }

    [Fact]
    public async Task CaricaContabile_Respinta_Ricaricabile_DiventaDaVerificare()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Firmata(x); x.StatoPagamento = StatoPagamento.ContabileRespinta; });
        Assert.True(await _svc.CaricaContabile(_ada, i.Id, "c.pdf", Pdf(), 20, default));
        var p = (await _svc.Elenco(_ada, default)).Single();
        Assert.Equal(StatoPagamento.ContabileDaVerificare, p.StatoPagamento);
        Assert.Null(p.MotivoRespinta);
        Assert.False(p.ContabileCaricabile);
    }

    [Fact]
    public async Task CaricaContabile_EstensioneNonAmmessa_LanciaContrattoNonValido()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => Firmata(x));
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.CaricaContabile(_ada, i.Id, "virus.exe", Pdf(), 20, default));
    }

    // ---- Endpoint ----

    static IFormFile File(string nome) => new FormFile(Pdf(), 0, 20, "file", nome);

    [Fact]
    public async Task EndpointContratto_PraticaAltrui_404()
    {
        await Setup();
        var i = await Pratica(_contattoBruno, 1, DateTime.UtcNow, x => Firmata(x));
        await AllegaContratto(i, "%PDF bruno", DateTime.UtcNow);
        Assert.IsType<NotFound>(await AccountSitoEndpoints.ContrattoPratica(_ada, i.Id, _svc, default));
    }

    [Fact]
    public async Task EndpointContabile_PraticaAltrui_404()
    {
        await Setup();
        var i = await Pratica(_contattoBruno, 1, DateTime.UtcNow, x => Firmata(x));
        Assert.IsType<NotFound>(await AccountSitoEndpoints.ContabilePratica(_ada, i.Id, File("c.pdf"), _svc, default));
    }

    [Fact]
    public async Task EndpointContabile_RegolaViolata_400ConMessaggio()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => { Firmata(x); x.StatoPagamento = StatoPagamento.Pagato; });
        var r = Assert.IsType<JsonHttpResult<MessaggioErrore>>(await AccountSitoEndpoints.ContabilePratica(_ada, i.Id, File("c.pdf"), _svc, default));
        Assert.Equal(400, r.StatusCode);
        Assert.Equal("La richiesta risulta già pagata.", r.Value!.Message);
    }

    [Fact]
    public async Task EndpointContabile_SenzaFile_400()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => Firmata(x));
        var r = Assert.IsType<JsonHttpResult<MessaggioErrore>>(await AccountSitoEndpoints.ContabilePratica(_ada, i.Id, null, _svc, default));
        Assert.Equal("Nessun file selezionato.", r.Value!.Message);
    }

    [Fact]
    public async Task EndpointContabile_Ok_204()
    {
        await Setup();
        var i = await Pratica(_contattoAda, 1, DateTime.UtcNow, x => Firmata(x));
        Assert.IsType<NoContent>(await AccountSitoEndpoints.ContabilePratica(_ada, i.Id, File("c.pdf"), _svc, default));
    }
}
