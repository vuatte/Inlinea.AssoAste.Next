using System.Text.RegularExpressions;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Impostazioni;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

/// <summary>Richiesta pagabile con link Stripe (totale 382,00) e servizio con Stripe ed email finti; usato anche dai test del webhook.</summary>
internal sealed class AmbientePagamento
{
    public sealed class StripeFinto : IStripe
    {
        public List<string> Chiamate { get; } = [];
        public List<SessioneDaCreare> Create { get; } = [];
        public Exception? Errore { get; set; }
        public Task<SessioneCreata> CreaSessione(SessioneDaCreare s, CancellationToken ct)
        {
            if (Errore is not null) throw Errore;
            Chiamate.Add("crea");
            Create.Add(s);
            return Task.FromResult(new SessioneCreata($"cs_{Create.Count}", $"https://checkout.stripe.test/cs_{Create.Count}"));
        }
        public Task ScadiSessione(string sessionId, CancellationToken ct) { Chiamate.Add($"scadi:{sessionId}"); return Task.CompletedTask; }
    }

    sealed class TrasportoFinto : IEmailTrasporto
    {
        public List<MessaggioEmail> Inviati { get; } = [];
        public Task Invia(MessaggioEmail m, CancellationToken ct) { Inviati.Add(m); return Task.CompletedTask; }
    }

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
        public Task<string> UrlFirma(string envelopeId, FirmatarioBusta f, string returnUrl, CancellationToken ct) => throw new NotSupportedException();
        public Task<byte[]> ScaricaFirmato(string envelopeId, CancellationToken ct) => throw new NotSupportedException();
    }

    readonly TrasportoFinto _trasporto = new();
    public AssoAsteDbContext Db { get; private set; } = null!;
    public ContrattoService Svc { get; private set; } = null!;
    public StripeFinto Stripe { get; } = new();
    public Guid Id { get; private set; }
    public string Codice { get; } = ContrattoService.NuovoCodice();
    public const long TotaleCentesimi = 38200;

    /// <summary>Testi HTML delle email allo staff.</summary>
    public List<string> Avvisi => _trasporto.Inviati.Select(m => System.Net.WebUtility.HtmlDecode(m.Email.Html)).ToList();

    public static async Task<AmbientePagamento> Crea(Action<Incident>? modifica = null, string urlPagamento = "https://backend.test/paga/")
    {
        var a = new AmbientePagamento();
        var db = a.Db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        await SeedModelliEmail.Esegui(db);
        var contatto = new Contatto { Nome = "Tadej", Cognome = "Pogacar", Email = "tadej@example.com" };
        var i = new Incident
        {
            ContattoId = contatto.Id, StatoId = 2, Numero = 650, Contratto = StatoContratto.Firmato,
            MetodoPagamento = MetodoPagamento.CartaLink, CodicePagamento = a.Codice,
        };
        var analisi = new Prodotto { Nome = "Analisi", Prezzo = 300m, AliquotaIva = 22m };
        var bollo = new Prodotto { Nome = "Bollo", Prezzo = 16m, AliquotaIva = 0m, BolloDigitale = true };
        var staff = new DestinatarioStaff { Nome = "Staff", Email = "staff@test" };
        db.AddRange(analisi, bollo, staff, new ProdottoDestinatarioStaff { ProdottoId = analisi.Id, DestinatarioStaffId = staff.Id });
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, ProdottoId = analisi.Id, Nome = "Analisi", Prezzo = 300m, AliquotaIva = 22m });
        i.Righe.Add(new IncidentRiga { IncidentId = i.Id, ProdottoId = bollo.Id, Nome = "Bollo", Prezzo = 16m, AliquotaIva = 0m });
        modifica?.Invoke(i);
        db.AddRange(contatto, i);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        a.Id = i.Id;

        var radice = Path.Combine(Path.GetTempPath(), "assoaste-pagamento-" + Guid.NewGuid().ToString("N"));
        var cfg = new ConfigurationBuilder().Build();
        var email = new EmailService(db, a._trasporto, new FileSystemAllegatoStorage(radice),
            Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false } }), new Ambiente());
        var assegnazione = new AssegnazioneService(db);
        a.Svc = new ContrattoService(db, email, new IncidentStateService(db, assegnazione), assegnazione,
            new Ambiente(), new FileSystemAllegatoStorage(radice), new DocuSignMuto(), a.Stripe,
            Options.Create(new StripeOptions { UrlPagamento = urlPagamento }), new ImpostazioniService(db),
            Options.Create(new AccountSitoOptions { UrlBase = "https://sito.test/" }), cfg, NullLogger<ContrattoService>.Instance);
        return a;
    }

    public async Task<Incident> Ricarica() => await Db.Incidenti.AsNoTracking().SingleAsync(x => x.Id == Id);
    public async Task<List<Attivita>> Attivita() => await Db.Attivita.AsNoTracking().Where(x => x.IncidentId == Id).ToListAsync();
}

public class PagamentoLinkTests
{
    const string NonDisponibile = "https://sito.test/pagamento?esito=non-disponibile";

    [Fact]
    public async Task Avvia_Pagabile_CreaSessioneConTotaleInCentesimiERestituisceUrlStripe()
    {
        var a = await AmbientePagamento.Crea();
        Assert.Equal("https://checkout.stripe.test/cs_1", await a.Svc.AvviaPagamento(a.Codice, default));
        var s = Assert.Single(a.Stripe.Create);
        Assert.Equal(AmbientePagamento.TotaleCentesimi, s.ImportoCentesimi);
        Assert.Equal(a.Id, s.IncidentId);
        Assert.Equal("tadej@example.com", s.Email);
        Assert.Contains("Analisi", s.Descrizione);
        Assert.Contains("Bollo", s.Descrizione);
        Assert.Equal("https://sito.test/pagamento?esito=completato", s.SuccessUrl);
        Assert.Equal("https://sito.test/pagamento?esito=annullato", s.CancelUrl);
        Assert.Equal("cs_1", (await a.Ricarica()).StripeSessionId);
    }

    [Fact]
    public async Task Avvia_ContrattoInviato_Ammesso()
    {
        var a = await AmbientePagamento.Crea(i => i.Contratto = StatoContratto.Inviato);
        Assert.StartsWith("https://checkout.stripe.test/", await a.Svc.AvviaPagamento(a.Codice, default));
    }

    [Fact]
    public async Task Avvia_GiaPagata_EsitoGiaPagato_NessunaSessione()
    {
        var a = await AmbientePagamento.Crea(i => i.StatoPagamento = StatoPagamento.Pagato);
        Assert.Equal("https://sito.test/pagamento?esito=gia-pagato", await a.Svc.AvviaPagamento(a.Codice, default));
        Assert.Empty(a.Stripe.Chiamate);
    }

    [Fact]
    public async Task Avvia_NonInAttesa_EsitoNonDisponibile()
    {
        var a = await AmbientePagamento.Crea(i => i.StatoId = 1);
        Assert.Equal(NonDisponibile, await a.Svc.AvviaPagamento(a.Codice, default));
        Assert.Empty(a.Stripe.Chiamate);
    }

    [Fact]
    public async Task Avvia_MetodoBonifico_EsitoNonDisponibile()
    {
        var a = await AmbientePagamento.Crea(i => i.MetodoPagamento = MetodoPagamento.Bonifico);
        Assert.Equal(NonDisponibile, await a.Svc.AvviaPagamento(a.Codice, default));
        Assert.Empty(a.Stripe.Chiamate);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA%")]
    [InlineData("")]
    public async Task Avvia_CodiceSconosciuto_StessoEsitoNonDisponibile(string codice)
    {
        var a = await AmbientePagamento.Crea();
        Assert.Equal(NonDisponibile, await a.Svc.AvviaPagamento(codice, default));
        Assert.Empty(a.Stripe.Chiamate);
    }

    [Fact]
    public async Task Avvia_SessionePrecedente_VieneScadutaPrimaDellaNuova()
    {
        var a = await AmbientePagamento.Crea(i => i.StripeSessionId = "cs_vecchia");
        await a.Svc.AvviaPagamento(a.Codice, default);
        Assert.Equal(["scadi:cs_vecchia", "crea"], a.Stripe.Chiamate);
        Assert.Equal("cs_1", (await a.Ricarica()).StripeSessionId);
    }

    [Fact]
    public async Task Avvia_ErroreStripe_EsitoNonDisponibile()
    {
        var a = await AmbientePagamento.Crea();
        a.Stripe.Errore = new StripeException("Stripe non risponde");
        Assert.Equal(NonDisponibile, await a.Svc.AvviaPagamento(a.Codice, default));
    }

    [Fact]
    public async Task Pagamento_Firmato_PagatoEAttivata()
    {
        var a = await AmbientePagamento.Crea();
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        var i = await a.Ricarica();
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(3, i.StatoId);
        var att = Assert.Single(await a.Attivita(), x => x.Oggetto == "Pagamento con carta ricevuto (link Stripe)");
        Assert.Contains("cs_1", att.Corpo);
        Assert.Contains("pi_1", att.Corpo);
        Assert.Empty(a.Avvisi);
    }

    [Fact]
    public async Task Pagamento_ContrattoInviato_PagatoMaNonAttivata()
    {
        var a = await AmbientePagamento.Crea(i => i.Contratto = StatoContratto.Inviato);
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        var i = await a.Ricarica();
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(2, i.StatoId);
    }

    [Fact]
    public async Task Pagamento_GiaPagata_AttivitaInEccessoEAvvisoStaff_StatoInvariato()
    {
        var a = await AmbientePagamento.Crea(i => { i.StatoPagamento = StatoPagamento.Pagato; i.StatoId = 3; });
        await a.Svc.PagamentoStripe("cs_2", "pi_2", a.Id, AmbientePagamento.TotaleCentesimi, default);
        var i = await a.Ricarica();
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(3, i.StatoId);
        var att = Assert.Single(await a.Attivita(), x => x.Tipo != TipoAttivita.Email);
        Assert.Equal("Pagamento Stripe in eccesso", att.Oggetto);
        Assert.Contains("cs_2", att.Corpo);
        Assert.Contains("pi_2", att.Corpo);
        Assert.Contains("382,00", att.Corpo);
        Assert.Contains(a.Avvisi, h => h.Contains("Pagamento Stripe doppio: rimborsare dalla Dashboard Stripe."));
    }

    [Fact]
    public async Task Pagamento_StessaSessioneRipetuta_Idempotente()
    {   // Stripe può consegnare lo stesso evento più volte: niente "in eccesso" né avvisi.
        var a = await AmbientePagamento.Crea();
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        var prima = (await a.Attivita()).Count;
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        Assert.Equal(prima, (await a.Attivita()).Count);
        Assert.Empty(a.Avvisi);
    }

    [Fact]
    public async Task Pagamento_MetodoBonifico_RegistratoComeCartaLink_ConMetodoPrecedenteNelCorpo()
    {
        var a = await AmbientePagamento.Crea(i => i.MetodoPagamento = MetodoPagamento.Bonifico);
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        var i = await a.Ricarica();
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(MetodoPagamento.CartaLink, i.MetodoPagamento);
        var att = Assert.Single(await a.Attivita(), x => x.Oggetto == "Pagamento con carta ricevuto (link Stripe)");
        Assert.Contains("Bonifico", att.Corpo);
    }

    [Fact]
    public async Task Pagamento_ImportoDiverso_RegistratoEAvvisoStaff()
    {
        var a = await AmbientePagamento.Crea();
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, 10000, default);
        Assert.Equal(StatoPagamento.Pagato, (await a.Ricarica()).StatoPagamento);
        Assert.Contains(a.Avvisi, h => h.Contains("Importo pagato con Stripe diverso dal totale della richiesta: verificare."));
    }

    [Fact]
    public async Task Pagamento_RichiestaAnnullata_RegistratoEAvvisoRimborso_NessunaTransizione()
    {
        var a = await AmbientePagamento.Crea(i => i.StatoId = 7);
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        var i = await a.Ricarica();
        Assert.Equal(StatoPagamento.Pagato, i.StatoPagamento);
        Assert.Equal(7, i.StatoId);
        Assert.Contains(a.Avvisi, h => h.Contains("Pagamento Stripe su una richiesta non più in attesa di attivazione: valutare il rimborso."));
    }

    [Theory]
    [InlineData(StatoContratto.Rifiutato)]
    [InlineData(StatoContratto.Generato)]
    public async Task Pagamento_ContrattoNonFirmatoNeInviato_RegistratoEAvvisoStaff(StatoContratto contratto)
    {
        var a = await AmbientePagamento.Crea(i => i.Contratto = contratto);
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        Assert.Equal(StatoPagamento.Pagato, (await a.Ricarica()).StatoPagamento);
        Assert.Contains(a.Avvisi, h => h.Contains("Pagamento Stripe con contratto non firmato: verificare ed eventualmente rimborsare."));
    }

    [Fact]
    public async Task Pagamento_ContrattoInviato_NessunAvvisoNonFirmato()
    {
        var a = await AmbientePagamento.Crea(i => i.Contratto = StatoContratto.Inviato);
        await a.Svc.PagamentoStripe("cs_1", "pi_1", a.Id, AmbientePagamento.TotaleCentesimi, default);
        Assert.Empty(a.Avvisi);
    }

    [Fact]
    public async Task Pagamento_RichiestaSconosciuta_NessunEffetto()
    {
        var a = await AmbientePagamento.Crea();
        await a.Svc.PagamentoStripe("cs_1", "pi_1", Guid.NewGuid(), AmbientePagamento.TotaleCentesimi, default);
        Assert.Equal(StatoPagamento.DaPagare, (await a.Ricarica()).StatoPagamento);
    }

    [Fact]
    public void NuovoCodice_43CaratteriBase64Url_DiversiTraLoro()
    {
        var c1 = ContrattoService.NuovoCodice();
        var c2 = ContrattoService.NuovoCodice();
        Assert.Matches(new Regex("^[A-Za-z0-9_-]{43}$"), c1);
        Assert.Matches(new Regex("^[A-Za-z0-9_-]{43}$"), c2);
        Assert.NotEqual(c1, c2);
    }

    [Theory]
    [InlineData("/paga/AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abcd", "/paga/AbCdEf…")]
    [InlineData("/backend/PAGA/AbCdEfGhIjKl?x=1", "/backend/PAGA/AbCdEf…")]
    [InlineData("/paga/abc", "/paga/abc")]
    [InlineData("/firma/AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abcd", "/firma/AbCdEf…")]
    [InlineData("/backend/firma/AbCdEfGhIjKl", "/backend/firma/AbCdEf…")]
    [InlineData("/api/richieste/1", "/api/richieste/1")]
    public void PathPerLog_CodiceDiPagaMascherato(string path, string atteso) =>
        Assert.Equal(atteso, PagamentoEndpoints.PathPerLog(path));

    [Fact]
    public async Task InviaLink_UrlPagamentoNonConfigurato_ErroreChiaro()
    {
        var a = await AmbientePagamento.Crea(urlPagamento: "");
        var e = await Assert.ThrowsAsync<ContrattoNonValidoException>(() => a.Svc.InviaLinkPagamento(a.Id, "staff", null, default));
        Assert.Contains("Stripe:UrlPagamento", e.Message);
        Assert.Empty(a.Avvisi); // nessuna email partita con un link rotto
    }

    [Fact]
    public async Task UrlPagamento_BaseSenzaBarraFinale()
    {
        var a = await AmbientePagamento.Crea();
        Assert.Equal($"https://backend.test/paga/{a.Codice}", a.Svc.UrlPagamento(await a.Ricarica()));
    }

    [Fact]
    public async Task CambiaMetodo_DaLinkABonifico_ScadeSessioneEResettaContabileRespinta()
    {
        var a = await AmbientePagamento.Crea(i => { i.StripeSessionId = "cs_9"; i.StatoPagamento = StatoPagamento.ContabileRespinta; });
        await a.Svc.CambiaMetodoPagamento(a.Id, MetodoPagamento.Bonifico, "staff", null, default);
        var i = await a.Ricarica();
        Assert.Equal(MetodoPagamento.Bonifico, i.MetodoPagamento);
        Assert.Equal(StatoPagamento.DaPagare, i.StatoPagamento);
        Assert.Null(i.StripeSessionId);
        Assert.Equal(["scadi:cs_9"], a.Stripe.Chiamate);
        Assert.Contains(await a.Attivita(), x => x.Oggetto == "Metodo di pagamento cambiato" && x.Corpo == "Da CartaLink a Bonifico");
        Assert.Empty(a.Avvisi); // nessuna email al cliente
    }

    [Fact]
    public async Task CambiaMetodo_DaBonificoALink_GeneraCodice()
    {
        var a = await AmbientePagamento.Crea(i => { i.MetodoPagamento = MetodoPagamento.Bonifico; i.CodicePagamento = null; });
        await a.Svc.CambiaMetodoPagamento(a.Id, MetodoPagamento.CartaLink, "staff", null, default);
        var i = await a.Ricarica();
        Assert.Equal(MetodoPagamento.CartaLink, i.MetodoPagamento);
        Assert.NotNull(i.CodicePagamento);
    }

    [Fact]
    public async Task CambiaMetodo_CartaNellaBusta_Rifiutato()
    {
        var a = await AmbientePagamento.Crea();
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => a.Svc.CambiaMetodoPagamento(a.Id, MetodoPagamento.Carta, "staff", null, default));
    }

    public static TheoryData<Action<Incident>> NonCambiabili => new()
    {
        i => i.Contratto = StatoContratto.Inviato,
        i => i.StatoPagamento = StatoPagamento.Pagato,
        i => i.StatoPagamento = StatoPagamento.ContabileDaVerificare,
        i => i.StatoId = 1,
    };

    [Theory]
    [MemberData(nameof(NonCambiabili))]
    public async Task CambiaMetodo_StatoNonAmmesso_RifiutatoSenzaModifiche(Action<Incident> stato)
    {
        var a = await AmbientePagamento.Crea(stato);
        await Assert.ThrowsAsync<ContrattoNonValidoException>(() => a.Svc.CambiaMetodoPagamento(a.Id, MetodoPagamento.Bonifico, "staff", null, default));
        Assert.Equal(MetodoPagamento.CartaLink, (await a.Ricarica()).MetodoPagamento);
    }
}

/// <summary>Per i test che non passano da Stripe.</summary>
internal sealed class StripeNonUsato : IStripe
{
    public Task<SessioneCreata> CreaSessione(SessioneDaCreare s, CancellationToken ct) => throw new NotSupportedException();
    public Task ScadiSessione(string sessionId, CancellationToken ct) => throw new NotSupportedException();
}
