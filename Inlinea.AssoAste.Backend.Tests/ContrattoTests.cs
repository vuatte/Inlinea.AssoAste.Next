using Aspose.Words;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public sealed class ContrattoTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-contratto-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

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
    AssoAsteDbContext _db = null!;
    ContrattoService _svc = null!;
    Guid _id;

    async Task Setup(MetodoPagamento preferenza = MetodoPagamento.Bonifico)
    {
        _db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _db.Database.EnsureCreated();
        await SeedModelliEmail.Esegui(_db);
        var contatto = new Contatto { Nome = "Tadej", Cognome = "Pogacar", Email = "tadej@example.com" };
        var i = new Incident { ContattoId = contatto.Id, StatoId = 2, PreferenzaPagamento = preferenza, Numero = 650 };
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, Nome = "Analisi", Prezzo = 300m, AliquotaIva = 22m });
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, Nome = "Bollo", Prezzo = 16m, AliquotaIva = 0m });
        _db.AddRange(contatto, i);
        await _db.SaveChangesAsync();
        _id = i.Id;
        var email = new EmailService(_db, _trasporto, new FileSystemAllegatoStorage(_radice),
            Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false } }), new Ambiente());
        var assegnazione = new AssegnazioneService(_db);
        _svc = new ContrattoService(_db, email, new IncidentStateService(_db, assegnazione), assegnazione,
            new EphemeralDataProtectionProvider(), new Ambiente(), new FileSystemAllegatoStorage(_radice));
    }

    /// <summary>Invia e restituisce il token del link di firma letto dall'email.</summary>
    async Task<string> Invia(MetodoPagamento metodo, string? corpo = null)
    {
        await _svc.Invia(_id, metodo, corpo, "DOM\\staff", "DOM\\staff", "https://be.test", default);
        var html = Assert.Single(_trasporto.Inviati).Email.Html;
        var inizio = html.IndexOf("/firma-simulata/", StringComparison.Ordinal) + "/firma-simulata/".Length;
        return html[inizio..html.IndexOf('"', inizio)];
    }

    async Task<Incident> Ricarica() => await _db.Incidenti.AsNoTracking().SingleAsync(x => x.Id == _id);

    [Fact]
    public void Calcola_IvaPerRigaArrotondata_SenzaSconto()
    {
        var t = ContrattoService.Calcola([
            new IncidentRiga { Nome = "a", Prezzo = 10.01m, AliquotaIva = 22m, Sconto = 50m },
            new IncidentRiga { Nome = "b", Prezzo = 16m, AliquotaIva = 0m },
        ]);
        Assert.Equal(26.01m, t.Imponibile);
        Assert.Equal(2.20m, t.Iva); // 10.01 * 22% = 2.2022 -> 2.20
        Assert.Equal(28.21m, t.Totale);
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
        var html = MotoreEmail.CompilaCorpo(ModelloContratto.Campi(i.Righe),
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
    public async Task Invia_ConTestoModificato_SoloPerQuestaRichiesta()
    {
        await Setup();
        var corpo = (await _svc.Testo(default)).Corpo + "<p>Clausola concordata per questo cliente.</p>";
        await Invia(MetodoPagamento.Bonifico, corpo);
        Assert.Contains("Clausola concordata", TestoPdf(Assert.Single(Assert.Single(_trasporto.Inviati).Allegati).Contenuto));
        Assert.Contains(await _db.Attivita.Where(a => a.IncidentId == _id).ToListAsync(), a => a.Corpo != null && a.Corpo.Contains("modificato per questa richiesta"));
        Assert.False((await _svc.Testo(default)).Modificato); // il modello resta quello
    }

    [Fact]
    public async Task Invia_EmailConPdfEStatoInviato()
    {
        await Setup();
        await Invia(MetodoPagamento.Carta);
        var allegato = Assert.Single(Assert.Single(_trasporto.Inviati).Allegati);
        Assert.StartsWith("Modulo Ordine CAS-", allegato.NomeFile);
        Assert.EndsWith(".pdf", allegato.NomeFile);
        var i = await Ricarica();
        Assert.Equal(StatoContratto.Inviato, i.Contratto);
        Assert.Equal(MetodoPagamento.Carta, i.MetodoPagamento);
        Assert.Contains(await _db.Attivita.Where(a => a.IncidentId == _id).ToListAsync(), a => a.Corpo != null && a.Corpo.Contains("aveva indicato Bonifico"));
    }

    [Fact]
    public async Task Firma_ConCarta_PagaEAttiva()
    {
        await Setup();
        var token = await Invia(MetodoPagamento.Carta);
        Assert.Equal(EsitoFirma.Firmato, await _svc.Firma(token, default));
        var i = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, i.Contratto);
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(3, i.StatoId); // In acquisizione dati
        Assert.Equal(EsitoFirma.GiaFirmato, await _svc.Firma(token, default));
    }

    [Fact]
    public async Task Firma_ConBonifico_NonAttiva_FinoAlPagamentoManuale()
    {
        await Setup();
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.SegnaPagato(_id, "bonifico", "DOM\\staff", null, default));
        var token = await Invia(MetodoPagamento.Bonifico);
        await _svc.Firma(token, default);
        var i = await Ricarica();
        Assert.Equal(StatoContratto.Firmato, i.Contratto);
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
        await _svc.Firma(await Invia(MetodoPagamento.Bonifico), default);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.CaricaContabile(_id, "c.exe", Pdf(), 4, null, null, default));
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.CaricaContabile(_id, "c.pdf", Pdf(), ContrattoService.MaxContabile + 1, null, null, default));
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => _svc.ConfermaContabile(_id, "DOM\\staff", null, default)); // niente da verificare
    }

    [Fact]
    public async Task Contabile_ConMetodoCarta_Rifiutata()
    {
        await Setup();
        await _svc.Firma(await Invia(MetodoPagamento.Bonifico), default);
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
        await _svc.Firma(await Invia(MetodoPagamento.Bonifico), default);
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
        await _svc.Firma(await Invia(MetodoPagamento.Bonifico), default);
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

    [Fact]
    public async Task Firma_LinkDiUnInvioPrecedente_Superato_ValeSoloLUltimo()
    {
        await Setup();
        var vecchio = await Invia(MetodoPagamento.Bonifico);
        _trasporto.Inviati.Clear();
        var nuovo = await Invia(MetodoPagamento.Carta); // il cliente ha cambiato idea: reinvio con la carta

        Assert.Equal(EsitoFirma.Superato, await _svc.Firma(vecchio, default));
        Assert.Equal(StatoContratto.Inviato, (await Ricarica()).Contratto);
        Assert.Equal(EsitoFirma.Firmato, await _svc.Firma(nuovo, default));
        Assert.Equal(StatoPagamento.Pagato, (await Ricarica()).StatoPagamento);
    }

    [Fact]
    public async Task Firma_TokenManomesso_NonValido()
    {
        await Setup();
        var token = await Invia(MetodoPagamento.Carta);
        Assert.Equal(EsitoFirma.NonValido, await _svc.Firma(token[..^2] + "xx", default));
        Assert.Equal(EsitoFirma.NonValido, await _svc.Firma("abc", default));
        Assert.Equal(StatoContratto.Inviato, (await Ricarica()).Contratto);
    }
}
