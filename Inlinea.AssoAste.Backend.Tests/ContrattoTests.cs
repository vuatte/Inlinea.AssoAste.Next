using Aspose.Words;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.Impostazioni;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public sealed class ContrattoTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-contratto-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); else if (File.Exists(_radice)) File.Delete(_radice); }

    sealed class TrasportoFinto : IEmailTrasporto
    {
        public List<MessaggioEmail> Inviati { get; } = [];
        public Task Invia(MessaggioEmail m, CancellationToken ct) { Inviati.Add(m); return Task.CompletedTask; }
    }

    sealed class Ambiente : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "test";
        // Modelli/Contratto.docx arriva nella cartella dei test con il progetto Backend referenziato.
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    readonly TrasportoFinto _trasporto = new();
    DbFallibile _db = null!;
    ContrattoService _svc = null!;
    Guid _id;

    sealed class DbFallibile(DbContextOptions<AssoAsteDbContext> o) : AssoAsteDbContext(o)
    {
        public bool FallisciSalvataggio { get; set; }
        /// <summary>Eseguita una volta prima del prossimo salvataggio: simula l'altro webhook che scrive nel frattempo.</summary>
        public Func<Task>? PrimaDelSalvataggio { get; set; }
        public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            if (FallisciSalvataggio) throw new InvalidOperationException("Salvataggio simulato fallito.");
            if (PrimaDelSalvataggio is { } h) { PrimaDelSalvataggio = null; await h(); }
            return await base.SaveChangesAsync(ct);
        }
    }

    string _nomeDb = "";

    /// <summary>Modifica la richiesta da un altro DbContext (come farebbe l'altro webhook), senza toccare quello del servizio.</summary>
    async Task ModificaAltrove(Action<Incident> m)
    {
        await using var altro = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(_nomeDb).Options);
        m(await altro.Incidenti.SingleAsync(x => x.Id == _id));
        await altro.SaveChangesAsync();
    }

    sealed class DocuSignFinto : IDocuSign
    {
        public List<BustaDaInviare> Create { get; } = [];
        public List<string> Annullati { get; } = [];
        public Exception? ErroreCrea { get; set; }
        public Exception? ErroreAnnulla { get; set; }
        public Task<string> CreaBusta(BustaDaInviare b, CancellationToken ct)
        {
            if (ErroreCrea is not null) throw ErroreCrea;
            Create.Add(b);
            return Task.FromResult($"env-{Create.Count}");
        }
        public List<string> Rimandati { get; } = [];
        public Exception? ErroreRimanda { get; set; }
        public Task RimandaEmail(string envelopeId, CancellationToken ct)
        {
            if (ErroreRimanda is not null) throw ErroreRimanda;
            Rimandati.Add(envelopeId);
            return Task.CompletedTask;
        }
        public Task Annulla(string envelopeId, string motivo, CancellationToken ct)
        {
            if (ErroreAnnulla is not null) throw ErroreAnnulla;
            Annullati.Add(envelopeId);
            return Task.CompletedTask;
        }
        public Task<string> UrlFirma(string envelopeId, FirmatarioBusta f, string returnUrl, CancellationToken ct) => throw new NotSupportedException();
        public Task<byte[]> ScaricaFirmato(string envelopeId, CancellationToken ct) { Scaricati++; return Task.FromResult(PdfFirmato); }
        public int Scaricati { get; set; }
        public byte[] PdfFirmato { get; set; } = "%PDF-firmato"u8.ToArray();
    }

    DocuSignFinto _docusign = new();
    AmbientePagamento.StripeFinto _stripe = new();

    async Task Setup(MetodoPagamento preferenza = MetodoPagamento.Bonifico, string? destinatariStaff = "staff@test", string? urlFirma = "https://backend.test/firma/")
    {
        _docusign = new();
        _stripe = new();
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DocuSign:UrlFirma"] = urlFirma,
        }).Build();
        _nomeDb = Guid.NewGuid().ToString();
        _db = new DbFallibile(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(_nomeDb).Options);
        _db.Database.EnsureCreated();
        await SeedModelliEmail.Esegui(_db);
        var contatto = new Contatto { Nome = "Tadej", Cognome = "Pogacar", Email = "tadej@example.com" };
        var i = new Incident { ContattoId = contatto.Id, StatoId = 2, PreferenzaPagamento = preferenza, Numero = 650 };
        var analisi = new Prodotto { Nome = "Analisi", Prezzo = 300m, AliquotaIva = 22m };
        var bollo = new Prodotto { Nome = "Bollo", Prezzo = 16m, AliquotaIva = 0m, BolloDigitale = true };
        _db.AddRange(analisi, bollo);
        if (destinatariStaff is not null)
        {
            var staff = new DestinatarioStaff { Nome = "Staff", Email = destinatariStaff };
            _db.AddRange(staff, new ProdottoDestinatarioStaff { ProdottoId = analisi.Id, DestinatarioStaffId = staff.Id });
        }
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, ProdottoId = analisi.Id, Nome = "Analisi", Prezzo = 300m, AliquotaIva = 22m });
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, ProdottoId = bollo.Id, Nome = "Bollo", Prezzo = 16m, AliquotaIva = 0m });
        _db.AddRange(contatto, i);
        await _db.SaveChangesAsync();
        _id = i.Id;
        var email = new EmailService(_db, _trasporto, new FileSystemAllegatoStorage(_radice),
            Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false } }), new Ambiente());
        var assegnazione = new AssegnazioneService(_db);
        _svc = new ContrattoService(_db, email, new IncidentStateService(_db, assegnazione), assegnazione,
            new Ambiente(), new FileSystemAllegatoStorage(_radice), _docusign, _stripe, Options.Create(new StripeOptions { UrlPagamento = "https://backend.test/paga/" }), new ImpostazioniService(_db), Options.Create(new AccountSitoOptions { UrlBase = "https://sito.test/" }), cfg, NullLogger<ContrattoService>.Instance);
    }

    /// <summary>Invia e segna il contratto firmato direttamente sul DB (l'esito vero arriva dal webhook).</summary>
    async Task Firmato(MetodoPagamento metodo)
    {
        await _svc.Invia(_id, metodo, null, "DOM\\staff", "DOM\\staff", default);
        (await _db.Incidenti.SingleAsync(x => x.Id == _id)).Contratto = StatoContratto.Firmato;
        await _db.SaveChangesAsync();
    }

    async Task<Incident> Ricarica() => await _db.Incidenti.AsNoTracking().SingleAsync(x => x.Id == _id);

    [Fact]
    public void Calcola_IvaPerRigaArrotondata_ScontoPercentualeDiRiga()
    {
        var t = ContrattoService.Calcola([
            new IncidentRiga { Nome = "a", Prezzo = 10.01m, AliquotaIva = 22m, Sconto = 50m },
            new IncidentRiga { Nome = "b", Prezzo = 16m, AliquotaIva = 0m },
        ]);
        Assert.Equal(21.01m, t.Imponibile); // 10.01 al 50% = 5.005 -> 5.01
        Assert.Equal(1.10m, t.Iva); // 5.01 * 22% = 1.1022 -> 1.10
        Assert.Equal(22.11m, t.Totale);
    }

    [Fact]
    public void Calcola_ScontoRichiesta_RipartitoSulleRighePerLIva()
    {
        var t = ContrattoService.Calcola([
            new IncidentRiga { Nome = "a", Prezzo = 300m, AliquotaIva = 22m },
            new IncidentRiga { Nome = "Bollo", Prezzo = 100m, AliquotaIva = 0m },
        ], 40m);
        Assert.Equal(40m, t.Sconto);
        Assert.Equal(360m, t.Imponibile);
        Assert.Equal(59.40m, t.Iva); // la riga al 22% porta 30 € di sconto: (300 - 30) * 22%
        Assert.Equal(419.40m, t.Totale);
    }

    [Fact]
    public async Task Righe_ModificaPrezzoEScontiRimozione_InTimelineConTotali()
    {
        await Setup();
        var analisi = (await _db.IncidentRighe.SingleAsync(r => r.IncidentId == _id && r.Nome == "Analisi")).Id;

        await _svc.ModificaRiga(_id, analisi, 250m, 10m, "DOM\\staff", "DOM\\staff", default);
        await _svc.ImpostaSconto(_id, 25m, "DOM\\staff", "DOM\\staff", default);
        await _svc.ModificaRiga(_id, analisi, 250m, 10m, "DOM\\staff", "DOM\\staff", default); // nessun cambiamento: niente timeline

        var i = await _db.Incidenti.AsNoTracking().Include(x => x.Righe).SingleAsync(x => x.Id == _id);
        Assert.Equal(25m, i.Sconto);
        Assert.Equal(216m, ContrattoService.Calcola(i).Imponibile); // 225 + 16 - 25
        var note = await _db.Attivita.Where(a => a.IncidentId == _id && a.Oggetto == "Prodotti della richiesta modificati").OrderBy(a => a.Data).Select(a => a.Corpo!).ToListAsync();
        Assert.Equal(2, note.Count);
        Assert.Contains("«Analisi»: prezzo € 300,00 → € 250,00, sconto 0% → 10%", note[0]);
        Assert.Contains("Totale: € 382,00 → € 290,50", note[0]);
        Assert.Contains("Sconto sulla richiesta: € 0,00 → € 25,00", note[1]);
        Assert.Equal("DOM\\staff", (await _db.IncidentAssegnatari.SingleAsync(a => a.IncidentId == _id)).Account);

        // Senza l'Analisi l'imponibile (16) è sotto lo sconto: la rimozione è rifiutata.
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.RimuoviRiga(_id, analisi, "DOM\\staff", null, default));
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.ModificaRiga(_id, analisi, 250m, 101m, "DOM\\staff", null, default));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _svc.RimuoviRiga(_id, Guid.NewGuid(), "DOM\\staff", null, default));
    }

    [Fact]
    public async Task Righe_AggiuntaDopoLaFirma_AvvisaEFaScadereLaSessioneStripe()
    {
        await Setup();
        var p = new Prodotto { Nome = "Assistenza", Prezzo = 100m, AliquotaIva = 22m };
        _db.Prodotti.Add(p);
        var inc = await _db.Incidenti.SingleAsync(x => x.Id == _id);
        (inc.Contratto, inc.StripeSessionId) = (StatoContratto.Firmato, "cs_vecchia");
        await _db.SaveChangesAsync();

        await _svc.AggiungiRiga(_id, p.Id, "DOM\\staff", null, default);

        Assert.Equal(3, await _db.IncidentRighe.CountAsync(r => r.IncidentId == _id));
        Assert.Null((await Ricarica()).StripeSessionId);
        var nota = (await _db.Attivita.SingleAsync(a => a.IncidentId == _id)).Corpo!;
        Assert.Contains("Aggiunto «Assistenza» (€ 100,00)", nota);
        Assert.Contains("il contratto firmato riporta il totale precedente", nota);
    }

    static string TestoPdf(byte[] pdf)
    {
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        // Aspose rilegge il PDF senza "€" e senza il testo bianco delle ancore DocuSign: si controllano gli importi.
        return new Document(new MemoryStream(pdf)).GetText();
    }

    [Fact]
    public async Task Genera_PdfConSegnapostoERighe()
    {
        await Setup();
        var testo = TestoPdf(await _svc.Genera(await _svc.Carica(_id, default), null, default));
        Assert.DoesNotContain("{{", testo);
        Assert.Contains("Il sottoscritto Tadej Pogacar", testo);
        Assert.Contains("Analisi", testo);
        Assert.Contains("Bollo", testo);
        Assert.Contains("316,00", testo); // imponibile
        Assert.Contains("382,00", testo); // totale con IVA 66,00
    }

    [Fact]
    public void Compila_AncoreDocuSignEValoriConEscape()
    {
        var c = new Contatto { Nome = "<b>Mario</b>", Cognome = "Rossi" };
        var i = new Incident { Contatto = c, Numero = 1 };
        i.Righe.Add(new IncidentRiga { Nome = "Analisi & stima", Prezzo = 10m, AliquotaIva = 22m });
        var html = MotoreEmail.CompilaCorpo(ModelloContratto.Campi(i),
            "<p>{{Cliente.Nominativo}}</p><p>{{Blocco.Servizi}}</p><p>{{Firma.Cliente}}</p>", ModelloContratto.Contesto(i));
        Assert.Contains("&lt;b&gt;Mario&lt;/b&gt; Rossi", html);
        Assert.Contains("Analisi &amp; stima", html);
        Assert.Contains("€ 12,20", html); // 10 + 2,20 di IVA
        Assert.Contains("color:#ffffff\">/f/</p>", html);
        Assert.DoesNotContain("<p><table", html); // il blocco sostituisce il paragrafo
    }

    [Fact]
    public async Task Modello_SalvaRipristina_EValidaISegnaposto()
    {
        await Setup();
        var originale = await _svc.Testo(default);
        Assert.False(originale.Modificato);
        Assert.Contains("{{Blocco.Servizi}}", originale.Corpo);

        var ex = await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.Salva("<p>{{Cliente.Nominativo}} {{Boh}}</p>", "DOM\\a", default));
        Assert.Contains("«Boh» non esiste", ex.Message);
        Assert.Contains("Tabella servizi", ex.Message); // obbligatorio mancante

        await _svc.Salva(originale.Corpo.Replace("Dichiarazioni del Cliente", "Dichiarazioni modificate"), "DOM\\a", default);
        var salvato = await _svc.Testo(default);
        Assert.True(salvato.Modificato);
        Assert.Equal("DOM\\a", salvato.ModificatoDa);
        Assert.Contains("Dichiarazioni modificate", TestoPdf(await _svc.Genera(null, null, default)));

        await _svc.Ripristina(default);
        Assert.Equal(originale.Corpo, (await _svc.Testo(default)).Corpo);
    }

    [Fact]
    public async Task TestoRichiesta_SegnapostoConIValoriReali()
    {
        await Setup();
        var t = await _svc.TestoRichiesta(_id, default);
        Assert.Contains("{{Cliente.Nominativo}}", t.Corpo); // il testo resta quello del modello
        Assert.Equal("tadej@example.com", t.Campi.Single(c => c.Chiave == "Cliente.Email").Esempio);
        Assert.Equal("Tadej Pogacar", t.Campi.Single(c => c.Chiave == "Cliente.Nominativo").Esempio);
        Assert.Equal("", t.Campi.Single(c => c.Chiave == "Blocco.Servizi").Esempio);
    }

    [Fact]
    public async Task Invia_ConTestoModificato_SoloPerQuestaRichiesta()
    {
        await Setup();
        var corpo = (await _svc.Testo(default)).Corpo + "<p>Clausola concordata per questo cliente.</p>";
        await _svc.Invia(_id, MetodoPagamento.Bonifico, corpo, "DOM\\staff", "DOM\\staff", default);
        Assert.Contains("Clausola concordata", TestoPdf(Assert.Single(_docusign.Create).Pdf));
        Assert.Contains(await _db.Attivita.Where(a => a.IncidentId == _id).ToListAsync(), a => a.Corpo != null && a.Corpo.Contains("modificato per questa richiesta"));
        Assert.False((await _svc.Testo(default)).Modificato); // il modello resta quello
    }

    [Fact]
    public async Task Invia_Carta_CreaBustaConImporto_EStatoInviato()
    {   // totale del Setup: 300 + 66 IVA + 16 bollo = 382.00
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", "DOM\\staff", default);
        var b = Assert.Single(_docusign.Create);
        Assert.Equal(382.00m, b.Importo);
        Assert.Equal(ContrattoService.NomeFile(await Ricarica()), b.NomeDocumento);
        Assert.StartsWith("Modulo Ordine", b.Oggetto); // dal modello docusign-busta
        Assert.DoesNotContain("<", b.Testo); // testo semplice
        Assert.Equal("tadej@example.com", b.Firmatario.Email);
        Assert.Equal("Tadej Pogacar", b.Firmatario.Nome);
        var i = await Ricarica();
        Assert.Equal((StatoContratto.Inviato, "env-1", MetodoPagamento.Carta), (i.Contratto, i.DocuSignEnvelopeId, i.MetodoPagamento));
        Assert.Empty(_trasporto.Inviati); // l'email la manda DocuSign
        var att = await _db.Attivita.Include(a => a.Allegati).Where(a => a.IncidentId == _id).ToListAsync();
        Assert.Contains(att, a => a.Corpo != null && a.Corpo.Contains("aveva indicato Bonifico"));
        Assert.Equal(b.NomeDocumento, Assert.Single(att.SelectMany(a => a.Allegati)).NomeFile);
    }

    [Fact]
    public async Task Invia_Bonifico_BustaSenzaImporto()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        Assert.Null(Assert.Single(_docusign.Create).Importo);
    }

    async Task Canale(CanaleEmailFirma c) => await new ImpostazioniService(_db).ImpostaCanaleEmailFirma(c, "t", default);

    [Fact]
    public async Task Invia_CanaleDocuSign_EmailDaDocuSign_CanaleSalvato()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        Assert.True(Assert.Single(_docusign.Create).EmailDaDocuSign);
        Assert.Equal(CanaleEmailFirma.DocuSign, (await Ricarica()).CanaleEmailFirma);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task Invia_CanaleAssoAste_BustaSenzaEmailDocuSign_EmailAssoAsteInviata()
    {
        await Setup();
        await Canale(CanaleEmailFirma.AssoAste);
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        Assert.False(Assert.Single(_docusign.Create).EmailDaDocuSign);
        Assert.Equal(CanaleEmailFirma.AssoAste, (await Ricarica()).CanaleEmailFirma);
        var m = Assert.Single(_trasporto.Inviati);
        Assert.Contains("tadej@example.com", m.Email.A);
        var codice = (await Ricarica()).CodicePagamento;
        Assert.NotNull(codice);
        Assert.Contains($"https://backend.test/firma/{codice}", m.Email.Html);
        Assert.Contains("https://sito.test/ListaTicket", m.Email.Html); // alternativa: area riservata
        Assert.Single(m.Allegati);
    }

    [Fact]
    public async Task Invia_AssoAste_SenzaUrlFirma_PulsanteVersoAreaRiservata()
    {
        await Setup(urlFirma: null);
        await Canale(CanaleEmailFirma.AssoAste);
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        var html = Assert.Single(_trasporto.Inviati).Email.Html;
        Assert.DoesNotContain("/firma/", html);
        Assert.Contains("https://sito.test/ListaTicket", html);
    }

    [Fact]
    public async Task Rimanda_AssoAste_PraticaSenzaCodice_CodiceGeneratoENellEmail()
    {
        await Setup();
        await Canale(CanaleEmailFirma.AssoAste);
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        (await _db.Incidenti.SingleAsync(x => x.Id == _id)).CodicePagamento = null; // pratica inviata prima del link diretto
        await _db.SaveChangesAsync();
        await _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default);
        var codice = (await Ricarica()).CodicePagamento;
        Assert.NotNull(codice);
        Assert.Contains($"https://backend.test/firma/{codice}", _trasporto.Inviati[^1].Email.Html);
    }

    [Fact]
    public async Task Rimanda_AssoAste_CodiceNonSalvato_NessunaEmailConLinkOrfano()
    {
        await Setup();
        await Canale(CanaleEmailFirma.AssoAste);
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        (await _db.Incidenti.SingleAsync(x => x.Id == _id)).CodicePagamento = null;
        await _db.SaveChangesAsync();
        _db.FallisciSalvataggio = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default));
        _db.FallisciSalvataggio = false;
        Assert.Single(_trasporto.Inviati); // solo l'email dell'invio: il rimando non parte con un codice mai salvato
    }

    [Fact]
    public async Task Invia_CanaleDocuSign_Bonifico_NessunCodice()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        Assert.Null((await Ricarica()).CodicePagamento);
    }

    [Fact]
    public async Task Invia_AssoAste_EmailNonParte_InviatoConErrore()
    {
        await Setup();
        await Canale(CanaleEmailFirma.AssoAste);
        var e = await Assert.ThrowsAsync<ContrattoNonValidoException>(async () =>
        {
            // Modello disattivato: l'email non parte, la busta c'è.
            (await _db.ModelliEmail.SingleAsync(x => x.Codice == "contratto-firma-assoaste")).Attivo = false;
            await _db.SaveChangesAsync();
            await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        });
        Assert.StartsWith("Busta creata ma email al cliente non inviata", e.Message);
        var i = await Ricarica();
        Assert.Equal((StatoContratto.Inviato, "env-1", CanaleEmailFirma.AssoAste), (i.Contratto, i.DocuSignEnvelopeId, i.CanaleEmailFirma));
        Assert.Empty(_docusign.Annullati);
    }

    [Fact]
    public async Task Rimanda_DocuSign_ChiamaRimandaEmail_Timeline()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        await _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default);
        Assert.Equal(["env-1"], _docusign.Rimandati);
        Assert.Contains(await _db.Attivita.Where(a => a.IncidentId == _id).ToListAsync(), a => a.Oggetto == "Email di firma rimandata (DocuSign)" && a.Autore == "DOM\\staff");
    }

    [Fact]
    public async Task Rimanda_AssoAste_RimandaEmailAssoAste_AncheSeImpostazioneCambiata()
    {
        await Setup();
        await Canale(CanaleEmailFirma.AssoAste);
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        await Canale(CanaleEmailFirma.DocuSign);
        await _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default);
        Assert.Equal(2, _trasporto.Inviati.Count);
        Assert.Empty(_docusign.Rimandati);
        Assert.Contains(await _db.Attivita.Where(a => a.IncidentId == _id).ToListAsync(), a => a.Oggetto == "Email di firma rimandata (AssoAste)");
    }

    [Fact]
    public async Task Rimanda_AssoAste_EmailNonParte_MessaggioDelRimando()
    {
        await Setup();
        await Canale(CanaleEmailFirma.AssoAste);
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        (await _db.ModelliEmail.SingleAsync(x => x.Codice == "contratto-firma-assoaste")).Attivo = false;
        await _db.SaveChangesAsync();
        var e = await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default));
        Assert.StartsWith("Email di firma non inviata: ", e.Message);
        Assert.DoesNotContain("Busta creata", e.Message);
        Assert.False(e.Message.TrimEnd().EndsWith(':'));
    }

    [Fact]
    public async Task Rimanda_CanaleNull_DocuSign()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        (await _db.Incidenti.SingleAsync(x => x.Id == _id)).CanaleEmailFirma = null; // contratto inviato prima di questa funzione
        await _db.SaveChangesAsync();
        await _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default);
        Assert.Single(_docusign.Rimandati);
    }

    [Theory]
    [InlineData("nonInviato")]
    [InlineData("firmato")]
    [InlineData("pagato")]
    [InlineData("fuoriAttesa")]
    public async Task Rimanda_NonInviatoOPagatoOFuoriAttesa_Rifiutato(string caso)
    {
        await Setup();
        if (caso != "nonInviato") await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        var i = await _db.Incidenti.SingleAsync(x => x.Id == _id);
        if (caso == "firmato") i.Contratto = StatoContratto.Firmato;
        if (caso == "pagato") i.StatoPagamento = StatoPagamento.Pagato;
        if (caso == "fuoriAttesa") i.StatoId = 1;
        await _db.SaveChangesAsync();
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default));
        Assert.Empty(_docusign.Rimandati);
    }

    [Fact]
    public async Task Rimanda_DocuSignGiu_ErroreNessunaAttivita()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        var prima = await _db.Attivita.CountAsync();
        _docusign.ErroreRimanda = new DocuSignException("DocuSign non raggiungibile.");
        var e = await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.RimandaEmailFirma(_id, "DOM\\staff", null, default));
        Assert.Equal("DocuSign non raggiungibile.", e.Message);
        Assert.Equal(prima, await _db.Attivita.CountAsync());
    }

    [Fact]
    public async Task Reinvio_AnnullaLaBustaPrecedente()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default);
        Assert.Equal(["env-1"], _docusign.Annullati);
        Assert.Equal("env-2", (await Ricarica()).DocuSignEnvelopeId);
    }

    [Fact]
    public async Task Reinvio_DopoFirma_SostituisceIlFirmato_EventoRipetutoVecchiaBustaIgnorato()
    {
        await Setup();
        await Firmato(MetodoPagamento.Bonifico);
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default);
        var i = await Ricarica();
        Assert.Equal(("env-2", StatoContratto.Inviato, MetodoPagamento.Carta), (i.DocuSignEnvelopeId, i.Contratto, i.MetodoPagamento));
        Assert.Empty(_docusign.Annullati); // busta completata: non si annulla su DocuSign
        Assert.Contains(await _db.Attivita.Select(a => a.Corpo).ToListAsync(), c => c != null && c.Contains("busta firmata annullata: env-1"));

        var prima = await _db.Attivita.CountAsync();
        await _svc.BustaCompletata("env-1", null, default);
        Assert.Equal(prima, await _db.Attivita.CountAsync());
        Assert.Equal(StatoContratto.Inviato, (await Ricarica()).Contratto);
    }

    [Fact]
    public async Task Reinvio_BustaGiaChiusa_ProcedeComunque()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        _docusign.ErroreAnnulla = new BustaNonAnnullabileException("chiusa");
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default);
        Assert.Empty(_docusign.Annullati);
        Assert.Equal("env-2", (await Ricarica()).DocuSignEnvelopeId);
    }

    [Fact]
    public async Task Reinvio_DocuSignGiu_BloccaENonCambiaStato()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        _docusign.ErroreAnnulla = new DocuSignException("DocuSign non raggiungibile.");
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default));
        Assert.Single(_docusign.Create);
        var i = await Ricarica();
        Assert.Equal(("env-1", MetodoPagamento.Bonifico), (i.DocuSignEnvelopeId, i.MetodoPagamento));
    }

    [Fact]
    public async Task Invia_CreaBustaFallisce_StatoInvariato()
    {
        await Setup();
        _docusign.ErroreCrea = new DocuSignException("DocuSign non raggiungibile.");
        var ex = await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", "DOM\\staff", default));
        Assert.Contains("non raggiungibile", ex.Message);
        Assert.Null((await Ricarica()).Contratto);
        Assert.Empty(await _db.Attivita.Where(a => a.IncidentId == _id).ToListAsync());
    }

    [Fact]
    public async Task Invia_StorageFallisce_NessunaChiamataADocuSign()
    {
        File.WriteAllText(_radice, "x"); // la cartella degli allegati non si può creare
        await Setup();
        await Assert.ThrowsAnyAsync<Exception>(() => _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default));
        Assert.Empty(_docusign.Create);
        Assert.Null((await Ricarica()).Contratto);
    }

    [Fact]
    public async Task Reinvio_ComponiFallisce_VecchiaBustaNonAnnullata()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        _db.ModelliEmail.Remove(await _db.ModelliEmail.SingleAsync(m => m.Codice == "docusign-busta"));
        await _db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default));
        Assert.Empty(_docusign.Annullati);
        var i = await Ricarica();
        Assert.Equal(("env-1", MetodoPagamento.Bonifico), (i.DocuSignEnvelopeId, i.MetodoPagamento));
    }

    [Fact]
    public async Task Invia_SalvataggioFallisce_BustaAppenaCreataAnnullata()
    {
        await Setup();
        _db.FallisciSalvataggio = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default));
        Assert.Equal(["env-1"], _docusign.Annullati);
        _db.FallisciSalvataggio = false;
        Assert.Null((await Ricarica()).Contratto);
    }

    [Fact]
    public async Task AnnullaBusta_DocuSignGiu_BloccaENonCambiaStato()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        _docusign.ErroreAnnulla = new DocuSignException("DocuSign non raggiungibile.");
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.AnnullaBusta(_id, "Dati errati", "DOM\\staff", null, default));
        var i = await Ricarica();
        Assert.Equal((StatoContratto.Inviato, "env-1"), (i.Contratto, i.DocuSignEnvelopeId));
    }

    [Fact]
    public async Task AnnullaBusta_BustaGiaChiusa_ProcedeComunque()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        _docusign.ErroreAnnulla = new BustaNonAnnullabileException("chiusa");
        await _svc.AnnullaBusta(_id, "Dati errati", "DOM\\staff", null, default);
        var i = await Ricarica();
        Assert.Equal((StatoContratto.Generato, (string?)null), (i.Contratto, i.DocuSignEnvelopeId));
    }

    [Fact]
    public async Task AnnullaBusta_TornaGenerato_EAzzeraEnvelope()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.AnnullaBusta(_id, " ", "DOM\\staff", null, default));
        await _svc.AnnullaBusta(_id, "Dati errati", "DOM\\staff", null, default);
        var i = await Ricarica();
        Assert.Equal((StatoContratto.Generato, (string?)null), (i.Contratto, i.DocuSignEnvelopeId));
        Assert.Equal(["env-1"], _docusign.Annullati);
        Assert.Contains(await _db.Attivita.Where(a => a.IncidentId == _id).ToListAsync(), a => a.Corpo == "Dati errati");
    }

    [Fact]
    public async Task AnnullaBusta_SenzaBustaInviata_Rifiutata()
    {
        await Setup();
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.AnnullaBusta(_id, "Boh", "DOM\\staff", null, default));
        await Firmato(MetodoPagamento.Bonifico);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.AnnullaBusta(_id, "Boh", "DOM\\staff", null, default));
    }

    [Fact]
    public async Task AvvisaStaff_ConDestinatari_InviaEmailInterna_SenzaDestinatari_NonInvia()
    {
        await Setup();
        await _svc.AvvisaStaff(await _svc.Carica(_id, default), "Il cliente ha firmato.", default);
        var m = Assert.Single(_trasporto.Inviati).Email;
        Assert.Equal(["staff@test"], m.A);
        Assert.Contains("Il cliente ha firmato.", m.Html);

        _trasporto.Inviati.Clear();
        await Setup(destinatariStaff: null);
        await _svc.AvvisaStaff(await _svc.Carica(_id, default), "x", default);
        Assert.Empty(_trasporto.Inviati);
        Assert.Contains("x", Assert.Single(_db.Attivita, a => a.Oggetto == "Notifica allo staff non inviata").Corpo);
    }

    [Fact]
    public async Task Pagamento_ConBonifico_NonAttiva_FinoAlPagamentoManuale()
    {
        await Setup();
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.SegnaPagato(_id, "bonifico", "DOM\\staff", null, default));
        await Firmato(MetodoPagamento.Bonifico);
        var i = await Ricarica();
        Assert.Equal(StatoPagamento.DaPagare, i.StatoPagamento);
        Assert.Equal(2, i.StatoId);

        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.SegnaPagato(_id, " ", "DOM\\staff", null, default));
        await _svc.SegnaPagato(_id, "Bonifico ricevuto il 19/11", "DOM\\staff", "DOM\\staff", default);
        i = await Ricarica();
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(3, i.StatoId);
    }

    static MemoryStream Pdf() => new([0x25, 0x50, 0x44, 0x46]);

    [Fact]
    public async Task Contabile_PrimaDellaFirmaOFormatoSbagliato_Rifiutata()
    {
        await Setup();
        var ex = await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.CaricaContabile(_id, "c.pdf", Pdf(), 4, null, null, default));
        Assert.Contains("dopo la firma", ex.Message);
        await Firmato(MetodoPagamento.Bonifico);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.CaricaContabile(_id, "c.exe", Pdf(), 4, null, null, default));
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.CaricaContabile(_id, "c.pdf", Pdf(), ContrattoService.MaxContabile + 1, null, null, default));
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.ConfermaContabile(_id, "DOM\\staff", null, default)); // niente da verificare
    }

    [Fact]
    public async Task Contabile_ConMetodoCarta_Rifiutata()
    {
        await Setup();
        await Firmato(MetodoPagamento.Bonifico);
        var i = await _db.Incidenti.SingleAsync(x => x.Id == _id);
        i.MetodoPagamento = MetodoPagamento.Carta; // firmato con carta ma pagamento non arrivato
        await _db.SaveChangesAsync();
        var ex = await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.CaricaContabile(_id, "c.pdf", Pdf(), 4, null, null, default));
        Assert.Contains("bonifico", ex.Message);
        Assert.Equal(StatoPagamento.DaPagare, (await Ricarica()).StatoPagamento);
    }

    [Fact]
    public async Task Contabile_DalSito_DaVerificare_ConfermaAttiva()
    {
        await Setup();
        await Firmato(MetodoPagamento.Bonifico);
        await _svc.CaricaContabile(_id, "Ricevuta Banca.PDF", Pdf(), 4, null, null, default);

        var i = await Ricarica();
        Assert.Equal(StatoPagamento.ContabileDaVerificare, i.StatoPagamento);
        Assert.Equal(2, i.StatoId); // non ancora attiva
        var a = await _db.Attivita.Include(x => x.Allegati).SingleAsync(x => x.IncidentId == _id && x.Oggetto!.StartsWith("Contabile"));
        Assert.Equal("Sito", a.Autore);
        var all = Assert.Single(a.Allegati);
        Assert.StartsWith("ContabileBonifico_", all.NomeFile);
        Assert.EndsWith(".pdf", all.NomeFile);
        Assert.Equal("application/pdf", all.Mime);
        Assert.True(new FileSystemAllegatoStorage(_radice).Esiste(all.Percorso, 4));

        await _svc.ConfermaContabile(_id, "DOM\\staff", "DOM\\staff", default);
        i = await Ricarica();
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(3, i.StatoId); // firmato + pagato → attivata
    }

    [Fact]
    public async Task Contabile_Respinta_EmailConMotivo_EPoiSiPuoRicaricare()
    {
        await Setup();
        await Firmato(MetodoPagamento.Bonifico);
        await _svc.CaricaContabile(_id, "c.jpg", Pdf(), 4, "DOM\\staff", "DOM\\staff", default);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.RespingiContabile(_id, " ", "DOM\\staff", null, default));

        await _svc.RespingiContabile(_id, "Importo diverso dal totale", "DOM\\staff", null, default);
        Assert.Equal(StatoPagamento.ContabileRespinta, (await Ricarica()).StatoPagamento);
        var email = _trasporto.Inviati.Last().Email;
        Assert.Equal(["tadej@example.com"], email.A);
        Assert.Contains("Importo diverso dal totale", email.Html);

        await _svc.CaricaContabile(_id, "nuova.png", Pdf(), 4, null, null, default);
        Assert.Equal(StatoPagamento.ContabileDaVerificare, (await Ricarica()).StatoPagamento);
    }

    async Task<string> ReinvioPoiCompletataVecchia(string stato = "paid")
    {
        await Setup(destinatariStaff: "staff@test");
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "staff", null, default);
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "staff", null, default);
        _trasporto.Inviati.Clear();
        await _svc.BustaCompletata("env-1", stato, default);
        return "env-1";
    }

    [Fact]
    public async Task Invia_TracciaLaBustaInTimeline()
    {
        await Setup();
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "staff", null, default);
        Assert.Contains(await Timeline(), a => a.Oggetto == "Contratto inviato per la firma (DocuSign)" && a.Corpo!.Contains("Busta: env-1"));
    }

    [Fact]
    public async Task BustaSuperataCompletata_AttivitaEAvvisoStaff_StatoInvariato()
    {
        await ReinvioPoiCompletataVecchia();
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Inviato, r.Contratto);
        Assert.Equal("env-2", r.DocuSignEnvelopeId);
        Assert.Equal(2, r.StatoId);
        Assert.Single((await Timeline()).Where(a => a.Oggetto == "Busta superata firmata dal cliente" && a.Corpo!.Contains("env-1")));
        Assert.Contains("superata", Assert.Single(_trasporto.Inviati).Email.Html);
    }

    [Fact]
    public async Task BustaSuperataCompletata_ConsegnataDueVolte_UnaSolaAttivita()
    {
        await ReinvioPoiCompletataVecchia();
        await _svc.BustaCompletata("env-1", "paid", default);
        Assert.Single((await Timeline()).Where(a => a.Oggetto == "Busta superata firmata dal cliente"));
        Assert.Single(_trasporto.Inviati);
    }

    [Fact]
    public async Task Webhook_BustaSconosciutaMaTracciabile_200_ERegistra()
    {
        const string corpo = """{"event":"envelope-completed","data":{"envelopeId":"env-1"}}""";
        await Setup(destinatariStaff: "staff@test");
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "staff", null, default);
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "staff", null, default);
        var ctx = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        ctx.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(corpo));
        ctx.Request.Headers["X-DocuSign-Signature-1"] = Convert.ToBase64String(System.Security.Cryptography.HMACSHA256.HashData("k"u8, System.Text.Encoding.UTF8.GetBytes(corpo)));
        var r = await DocuSignWebhook.RiceviAsync(ctx.Request, _db, _svc, Options.Create(new DocuSignOptions { HmacKey = "k" }), NullLogger<ContrattoService>.Instance, default);
        Assert.Equal(200, ((Microsoft.AspNetCore.Http.IStatusCodeHttpResult)r).StatusCode);
        Assert.Contains(await Timeline(), a => a.Oggetto == "Busta superata firmata dal cliente");
    }

    async Task<Incident> Inviata(MetodoPagamento metodo)
    {
        await Setup(metodo);
        await _svc.Invia(_id, metodo, null, "DOM\\staff", null, default);
        return await Ricarica();
    }

    async Task<List<Attivita>> Timeline() => await _db.Attivita.Include(a => a.Allegati).Where(a => a.IncidentId == _id).ToListAsync();

    [Fact]
    public async Task Completata_Carta_Paid_FirmatoPagatoEAttiva()
    {
        var i = await Inviata(MetodoPagamento.Carta);
        await _svc.BustaCompletata("env-1", "PAID", default);
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, r.Contratto);
        Assert.Equal(StatoPagamento.Pagato, r.StatoPagamento);
        Assert.Equal(3, r.StatoId);
        var pdf = (await Timeline()).SelectMany(a => a.Allegati).Where(a => a.NomeFile == ContrattoService.NomeFile(i)).ToList();
        Assert.Equal(2, pdf.Count); // inviato + firmato
        Assert.Contains(await Timeline(), a => a.Oggetto == "Pagamento con carta ricevuto in DocuSign");
    }

    [Fact]
    public async Task Completata_Bonifico_FirmatoNonPagato()
    {
        await Inviata(MetodoPagamento.Bonifico);
        await _svc.BustaCompletata("env-1", null, default);
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, r.Contratto);
        Assert.NotEqual(StatoPagamento.Pagato, r.StatoPagamento);
        Assert.Equal(2, r.StatoId);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task Completata_Carta_NonPaid_FirmatoNonPagato_AvvisoStaff()
    {
        await Inviata(MetodoPagamento.Carta);
        await _svc.BustaCompletata("env-1", "pending", default);
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, r.Contratto);
        Assert.NotEqual(StatoPagamento.Pagato, r.StatoPagamento);
        Assert.Equal(["staff@test"], Assert.Single(_trasporto.Inviati).Email.A);
    }


    [Fact]
    public async Task Completata_Carta_PaymentComplete_Pagato()
    {
        await Inviata(MetodoPagamento.Carta);
        await _svc.BustaCompletata("env-1", "payment_complete", default);
        Assert.Equal(StatoPagamento.Pagato, (await Ricarica()).StatoPagamento);
    }

    [Fact]
    public async Task Completata_Carta_AuthComplete_FirmatoNonPagato_AvvisoStaff()
    {
        await Inviata(MetodoPagamento.Carta);
        await _svc.BustaCompletata("env-1", "auth_complete", default);
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, r.Contratto);
        Assert.NotEqual(StatoPagamento.Pagato, r.StatoPagamento);
        Assert.Single(_trasporto.Inviati);
    }
    [Fact]
    public async Task Completata_DueVolte_UnSoloPdfEStato()
    {
        await Inviata(MetodoPagamento.Carta);
        await _svc.BustaCompletata("env-1", "paid", default);
        await _svc.BustaCompletata("env-1", "paid", default);
        Assert.Equal(1, _docusign.Scaricati);
        Assert.Equal(2, (await Timeline()).SelectMany(a => a.Allegati).Count());
        Assert.Equal(3, (await Ricarica()).StatoId);
    }

    [Fact]
    public async Task Completata_BustaSuperata_Ignorata()
    {
        await Inviata(MetodoPagamento.Bonifico);
        await _svc.Invia(_id, MetodoPagamento.Bonifico, null, "DOM\\staff", null, default); // reinvio: env-2
        await _svc.BustaCompletata("env-1", null, default);
        Assert.Equal(StatoContratto.Inviato, (await Ricarica()).Contratto);
        Assert.Equal(0, _docusign.Scaricati);
    }

    [Fact]
    public async Task Completata_RichiestaNonInAttesa_Niente_Attivazione_AvvisoStaff()
    {
        await Inviata(MetodoPagamento.Carta);
        (await _db.Incidenti.SingleAsync(x => x.Id == _id)).StatoId = 7; // Annullata
        await _db.SaveChangesAsync();
        await _svc.BustaCompletata("env-1", "paid", default);
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, r.Contratto);
        Assert.Equal(StatoPagamento.Pagato, r.StatoPagamento);
        Assert.Equal(7, r.StatoId);
        Assert.Contains("rimborso", Assert.Single(_trasporto.Inviati).Email.Html);
    }

    [Fact]
    public async Task Rifiutata_ContrattoRifiutato_MotivoInTimeline_AvvisoStaff()
    {
        var prima = await Inviata(MetodoPagamento.Carta);
        await _svc.BustaRifiutata("env-1", "Importo errato", default);
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Rifiutato, r.Contratto);
        Assert.Equal(prima.StatoPagamento, r.StatoPagamento);
        Assert.Equal("Importo errato", (await Timeline()).Single(a => a.Oggetto == "Contratto rifiutato dal cliente").Corpo);
        Assert.Contains("Importo errato", Assert.Single(_trasporto.Inviati).Email.Html);
    }

    // --- Carta con link Stripe (spec 2026-12-03-pagamento-stripe) ---

    async Task Modifica(Action<Incident> m)
    {
        m(await _db.Incidenti.SingleAsync(x => x.Id == _id));
        await _db.SaveChangesAsync();
    }

    List<MessaggioEmail> AlCliente => _trasporto.Inviati.Where(m => m.Email.A.Contains("tadej@example.com")).ToList();
    List<MessaggioEmail> AlloStaff => _trasporto.Inviati.Where(m => m.Email.A.Contains("staff@test")).ToList();

    [Fact]
    public async Task Invia_CartaLink_BustaSenzaImporto_MetodoSalvato_CodiceGenerato()
    {
        await Setup(MetodoPagamento.Carta);
        await _svc.Invia(_id, MetodoPagamento.CartaLink, null, "DOM\\staff", null, default);
        Assert.Null(Assert.Single(_docusign.Create).Importo);
        var i = await Ricarica();
        Assert.Equal(MetodoPagamento.CartaLink, i.MetodoPagamento);
        Assert.Equal(43, i.CodicePagamento?.Length);
    }

    [Fact]
    public async Task Invia_Carta_NessunCodice()
    {
        await Setup(MetodoPagamento.Carta);
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default);
        Assert.Null((await Ricarica()).CodicePagamento);
    }

    [Fact]
    public async Task Invia_Reinvio_ScadeSessioneStripeAperta()
    {
        await Inviata(MetodoPagamento.CartaLink);
        var codice = (await Ricarica()).CodicePagamento;
        await Modifica(i => i.StripeSessionId = "cs_aperta");
        await _svc.Invia(_id, MetodoPagamento.CartaLink, null, "DOM\\staff", null, default);
        Assert.Equal(["scadi:cs_aperta"], _stripe.Chiamate);
        var r = await Ricarica();
        Assert.Null(r.StripeSessionId);
        Assert.Equal(codice, r.CodicePagamento); // il link resta lo stesso
    }

    [Fact]
    public async Task AnnullaBusta_ScadeSessioneStripeAperta()
    {
        await Inviata(MetodoPagamento.CartaLink);
        await Modifica(i => i.StripeSessionId = "cs_aperta");
        await _svc.AnnullaBusta(_id, "Dati errati", "DOM\\staff", null, default);
        Assert.Equal(["scadi:cs_aperta"], _stripe.Chiamate);
        Assert.Null((await Ricarica()).StripeSessionId);
    }

    [Fact]
    public async Task BustaCompletata_CartaLink_EmailLinkInviataConCodice_NessunAvvisoNonConfermato()
    {
        await Inviata(MetodoPagamento.CartaLink);
        await _svc.BustaCompletata("env-1", null, default);
        var r = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, r.Contratto);
        Assert.Equal(2, r.StatoId);
        var m = Assert.Single(_trasporto.Inviati); // nessun avviso "pagamento non confermato" allo staff
        Assert.Equal(["tadej@example.com"], m.Email.A);
        Assert.Contains($"https://backend.test/paga/{r.CodicePagamento}", m.Email.Html);
        Assert.Contains("Paga ora", m.Email.Html);
        Assert.Equal("sistema", (await Timeline()).Single(a => a.Oggetto == "Link di pagamento inviato").Autore);
    }

    [Fact]
    public async Task BustaCompletata_CartaLink_EmailFallita_AvvisoStaff_FirmaRegistrata()
    {
        await Inviata(MetodoPagamento.CartaLink);
        (await _db.ModelliEmail.SingleAsync(x => x.Codice == ContrattoService.ModelloLinkPagamento)).Attivo = false;
        await _db.SaveChangesAsync();
        await _svc.BustaCompletata("env-1", null, default);
        Assert.Equal(StatoContratto.Firmato, (await Ricarica()).Contratto);
        Assert.Empty(AlCliente);
        Assert.Contains("link di pagamento", Assert.Single(AlloStaff).Email.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(await Timeline(), a => a.Oggetto == "Link di pagamento inviato");
    }

    [Fact]
    public async Task BustaCompletata_CartaLink_GiaPagata_AttivaSenzaEmail()
    {   // pagamento Stripe arrivato prima del webhook DocuSign
        await Inviata(MetodoPagamento.CartaLink);
        await Modifica(i => i.StatoPagamento = StatoPagamento.Pagato);
        await _svc.BustaCompletata("env-1", null, default);
        Assert.Equal(3, (await Ricarica()).StatoId);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task InviaLink_Firmato_GeneraCodiceInviaEmailEAttivita_RestituisceUrl()
    {
        await Setup(MetodoPagamento.Carta);
        await Firmato(MetodoPagamento.Carta);
        Assert.Null((await Ricarica()).CodicePagamento);
        var url = await _svc.InviaLinkPagamento(_id, "DOM\\staff", "DOM\\staff", default);
        var r = await Ricarica();
        Assert.Equal(43, r.CodicePagamento?.Length);
        Assert.Equal($"https://backend.test/paga/{r.CodicePagamento}", url);
        Assert.Equal(MetodoPagamento.CartaLink, r.MetodoPagamento);
        Assert.Contains(url, Assert.Single(AlCliente).Email.Html);
        Assert.Equal("DOM\\staff", (await Timeline()).Single(a => a.Oggetto == "Link di pagamento inviato").Autore);
    }

    [Fact]
    public async Task InviaLink_DaBonifico_CambiaMetodoInCartaLink()
    {
        await Setup();
        await Firmato(MetodoPagamento.Bonifico);
        await _svc.InviaLinkPagamento(_id, "DOM\\staff", null, default);
        Assert.Equal(MetodoPagamento.CartaLink, (await Ricarica()).MetodoPagamento);
    }

    [Fact]
    public async Task InviaLink_CodiceEsistente_Riusato()
    {
        await Setup();
        await Firmato(MetodoPagamento.CartaLink);
        var codice = (await Ricarica()).CodicePagamento!;
        Assert.EndsWith("/" + codice, await _svc.InviaLinkPagamento(_id, "DOM\\staff", null, default));
        Assert.Equal(codice, (await Ricarica()).CodicePagamento);
    }

    [Fact]
    public async Task InviaLink_NonFirmato_Errore()
    {
        await Inviata(MetodoPagamento.CartaLink);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.InviaLinkPagamento(_id, "DOM\\staff", null, default));
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task InviaLink_GiaPagata_Errore()
    {
        await Setup();
        await Firmato(MetodoPagamento.CartaLink);
        await Modifica(i => i.StatoPagamento = StatoPagamento.Pagato);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.InviaLinkPagamento(_id, "DOM\\staff", null, default));
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task InviaLink_NonInAttesa_Errore()
    {
        await Setup();
        await Firmato(MetodoPagamento.CartaLink);
        await Modifica(i => i.StatoId = 7);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.InviaLinkPagamento(_id, "DOM\\staff", null, default));
        Assert.Empty(_trasporto.Inviati);
    }

    // --- Revisione finale: pagamento prima della firma, webhook concorrenti ---

    [Fact]
    public async Task Invia_Carta_GiaPagata_BustaSenzaImporto()
    {   // pagata con il link prima della firma, poi reinviata con "Carta": niente secondo addebito in DocuSign
        await Setup();
        await Modifica(i => i.StatoPagamento = StatoPagamento.Pagato);
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default);
        Assert.Null(Assert.Single(_docusign.Create).Importo);
    }

    [Fact]
    public async Task Rifiutata_ScadeSessioneStripeAperta()
    {
        await Inviata(MetodoPagamento.CartaLink);
        await Modifica(i => i.StripeSessionId = "cs_aperta");
        await _svc.BustaRifiutata("env-1", "No", default);
        Assert.Equal(["scadi:cs_aperta"], _stripe.Chiamate);
        Assert.Null((await Ricarica()).StripeSessionId);
    }

    [Fact]
    public async Task SegnaPagato_ScadeSessioneStripeAperta()
    {
        await Setup();
        await Firmato(MetodoPagamento.CartaLink);
        await Modifica(i => i.StripeSessionId = "cs_aperta");
        await _svc.SegnaPagato(_id, "Bonifico ricevuto", "DOM\\staff", null, default);
        Assert.Equal(["scadi:cs_aperta"], _stripe.Chiamate);
        Assert.Null((await Ricarica()).StripeSessionId);
    }

    [Fact]
    public async Task ConfermaContabile_ScadeSessioneStripeAperta()
    {
        await Setup();
        await Firmato(MetodoPagamento.Bonifico);
        await _svc.CaricaContabile(_id, "c.pdf", Pdf(), 4, null, null, default);
        await Modifica(i => i.StripeSessionId = "cs_aperta");
        await _svc.ConfermaContabile(_id, "DOM\\staff", null, default);
        Assert.Equal(["scadi:cs_aperta"], _stripe.Chiamate);
        Assert.Null((await Ricarica()).StripeSessionId);
    }

    [Fact]
    public async Task Completata_Carta_GiaPagata_PagatoInBusta_PagamentoInEccessoEAvviso()
    {
        await Inviata(MetodoPagamento.Carta);
        await Modifica(i => i.StatoPagamento = StatoPagamento.Pagato);
        await _svc.BustaCompletata("env-1", "payment_complete", default);
        var r = await Ricarica();
        Assert.Equal(3, r.StatoId); // firmata e già pagata: attivata
        Assert.Contains(await Timeline(), a => a.Oggetto == "Pagamento in eccesso" && a.Corpo!.Contains("env-1"));
        Assert.DoesNotContain(await Timeline(), a => a.Oggetto == "Pagamento con carta ricevuto in DocuSign");
        Assert.Contains("Pagamento doppio", Assert.Single(AlloStaff).Email.Html);
    }

    [Fact]
    public async Task Completata_Carta_GiaPagata_SenzaPagamentoInBusta_AttivaSenzaAvvisi()
    {   // busta Carta senza importo perché già pagata: nessun avviso "non confermato"
        await Setup();
        await Modifica(i => i.StatoPagamento = StatoPagamento.Pagato);
        await _svc.Invia(_id, MetodoPagamento.Carta, null, "DOM\\staff", null, default);
        await _svc.BustaCompletata("env-1", null, default);
        Assert.Equal(3, (await Ricarica()).StatoId);
        Assert.Empty(AlloStaff);
    }

    [Fact]
    public async Task Completata_CartaLink_PagamentoStripeConcorrente_AttivataSenzaEmailLink()
    {   // il webhook Stripe salva il pagamento dopo che quello DocuSign ha letto la richiesta
        await Inviata(MetodoPagamento.CartaLink);
        _db.PrimaDelSalvataggio = () => ModificaAltrove(i => i.StatoPagamento = StatoPagamento.Pagato);
        await _svc.BustaCompletata("env-1", null, default);
        var r = await Ricarica();
        Assert.Equal((StatoContratto.Firmato, StatoPagamento.Pagato, 3), (r.Contratto, r.StatoPagamento, r.StatoId));
        Assert.Empty(AlCliente);
    }

    [Fact]
    public async Task PagamentoStripe_FirmaConcorrente_Attivata()
    {   // il webhook DocuSign salva la firma dopo che quello Stripe ha letto la richiesta
        await Inviata(MetodoPagamento.CartaLink);
        _db.PrimaDelSalvataggio = () => ModificaAltrove(i => i.Contratto = StatoContratto.Firmato);
        await _svc.PagamentoStripe("cs_1", "pi_1", _id, AmbientePagamento.TotaleCentesimi, default);
        var r = await Ricarica();
        Assert.Equal((StatoContratto.Firmato, StatoPagamento.Pagato, 3), (r.Contratto, r.StatoPagamento, r.StatoId));
    }
}
