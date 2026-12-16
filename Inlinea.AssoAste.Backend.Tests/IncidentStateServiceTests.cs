using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class IncidentStateServiceTests
{
    // shortcut: provider InMemory (niente SQL reale: sequence e indici filtrati non provati), upgrade a Testcontainers quando c'e' Docker sul build agent.
    static (AssoAsteDbContext db, IncidentStateService svc, Guid id) Setup(int statoId = 1, IDocuSign? docusign = null, StatoContratto? contratto = null, string? envelope = null)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        var contatto = new Contatto();
        var inc = new Incident { ContattoId = contatto.Id, StatoId = statoId, Contratto = contratto, DocuSignEnvelopeId = envelope };
        db.AddRange(contatto, inc);
        db.SaveChanges();
        return (db, new IncidentStateService(db, new AssegnazioneService(db), docusign), inc.Id);
    }

    [Fact]
    public async Task EventoAutomaticoValido_CambiaStatoEScriveTimeline()
    {
        var (db, svc, id) = Setup();
        var s = await svc.Applica(id, "PraticaCreata", "sistema");
        Assert.Equal("InAttesaAttivazione", s.Codice);
        var riga = Assert.Single(db.Attivita);
        Assert.Equal(TipoAttivita.CambioStato, riga.Tipo);
        Assert.Equal(OrigineAttivita.Sistema, riga.Origine);
    }

    [Fact]
    public async Task EventoNonAmmessoDalloStato_Rifiutato()
    {
        var (db, svc, id) = Setup();
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Applica(id, "Completata", "sistema", manuale: true));
        Assert.Empty(db.Attivita);
    }

    [Fact]
    public async Task EventoRiservatoAlloStaff_RifiutatoSeNonManuale()
    {
        var (_, svc, id) = Setup(statoId: 4);
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Applica(id, "LavorazioneIniziata", "sistema"));
        var s = await svc.Applica(id, "LavorazioneIniziata", "mario", manuale: true);
        Assert.Equal("LavorazioneIniziata", s.Codice);
    }

    [Fact]
    public async Task Annullamento_RichiedeMotivo_CheFinisceInTimeline()
    {
        var (db, svc, id) = Setup(statoId: 4);
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Applica(id, "Annullata", "mario", manuale: true, motivo: " "));
        var s = await svc.Applica(id, "Annullata", "mario", manuale: true, motivo: "cliente rinuncia");
        Assert.Equal("Annullata", s.Codice);
        Assert.Equal("Evento Annullata: cliente rinuncia", Assert.Single(db.Attivita).Corpo);
    }

    [Fact]
    public async Task Forzatura_SenzaMotivoRifiutata_ConMotivoTracciata()
    {
        var (db, svc, id) = Setup();
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Forza(id, 4, "  ", "mario"));
        await svc.Forza(id, 4, "caso particolare", "mario");
        var riga = Assert.Single(db.Attivita);
        Assert.Contains("caso particolare", riga.Corpo);
        Assert.Equal("mario", riga.Autore);
    }

    [Fact]
    public async Task Forzatura_StessoStatoOStatoInesistente_Rifiutata()
    {
        var (_, svc, id) = Setup();
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Forza(id, 1, "x", "mario"));
        await Assert.ThrowsAsync<TransizioneNonValidaException>(() => svc.Forza(id, 99, "x", "mario"));
    }

    [Fact]
    public async Task RichiestaInesistente_NotFound() =>
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Setup().svc.Applica(Guid.NewGuid(), "PraticaCreata", "sistema"));

    sealed class Finto : IDocuSign
    {
        public List<string> Annullati { get; } = [];
        public Exception? Errore { get; set; }
        public Task<string> CreaBusta(BustaDaInviare b, CancellationToken ct) => throw new NotSupportedException();
        public Task RimandaEmail(string envelopeId, CancellationToken ct) => throw new NotSupportedException();
        public Task Annulla(string envelopeId, string motivo, CancellationToken ct)
        {
            if (Errore is not null) throw Errore;
            Annullati.Add(envelopeId);
            return Task.CompletedTask;
        }
        public Task<string> UrlFirma(string envelopeId, FirmatarioBusta f, string returnUrl, CancellationToken ct) => throw new NotSupportedException();
        public Task<byte[]> ScaricaFirmato(string envelopeId, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Forza_DaAttesaConBustaInviata_AnnullaBusta()
    {
        var ds = new Finto();
        var (db, svc, id) = Setup(2, ds, StatoContratto.Inviato, "env-1");
        await svc.Forza(id, 4, "chiusa", "mario");
        Assert.Equal(["env-1"], ds.Annullati);
        var inc = db.Incidenti.Single(i => i.Id == id);
        Assert.Equal(StatoContratto.Generato, inc.Contratto);
        Assert.Null(inc.DocuSignEnvelopeId);
        Assert.Contains(db.Attivita, a => a.Oggetto == "Busta DocuSign annullata");
    }

    [Fact]
    public async Task Annullata_DocuSignGiu_CambioStatoRiesce_ErroreInTimeline()
    {
        var ds = new Finto { Errore = new DocuSignException("DocuSign non raggiungibile.") };
        var (db, svc, id) = Setup(2, ds, StatoContratto.Inviato, "env-1");
        await svc.Forza(id, 4, "chiusa", "mario");
        var inc = db.Incidenti.Single(i => i.Id == id);
        Assert.Equal(4, inc.StatoId);
        Assert.Equal("env-1", inc.DocuSignEnvelopeId);
        Assert.Equal(StatoContratto.Inviato, inc.Contratto);
        Assert.Contains(db.Attivita, a => a.Oggetto == "Annullamento della busta DocuSign non riuscito" && a.Corpo!.Contains("non raggiungibile"));
    }

    [Fact]
    public async Task BustaGiaChiusa_BustaEContrattoRestano_StatoCambia_NotaInTimeline()
    {
        var ds = new Finto { Errore = new BustaNonAnnullabileException("chiusa") };
        var (db, svc, id) = Setup(2, ds, StatoContratto.Inviato, "env-1");
        await svc.Forza(id, 4, "chiusa", "mario");
        var inc = db.Incidenti.Single(i => i.Id == id);
        Assert.Equal(4, inc.StatoId);
        Assert.Equal("env-1", inc.DocuSignEnvelopeId);
        Assert.Equal(StatoContratto.Inviato, inc.Contratto);
        Assert.Contains(db.Attivita, a => a.Oggetto == "Busta DocuSign non annullabile (già chiusa): si attende la notifica di DocuSign");
    }

    [Fact]
    public async Task Applica_DaAttesaConBustaInviata_AnnullaBusta()
    {
        var ds = new Finto();
        var (db, svc, id) = Setup(2, ds, StatoContratto.Inviato, "env-1");
        await svc.Applica(id, "AttivazioneCompletata", "sistema");
        Assert.Equal(["env-1"], ds.Annullati);
        Assert.Null(db.Incidenti.Single().DocuSignEnvelopeId);
    }

    [Fact]
    public async Task AttivazioneCompletata_NonToccaLaBusta()
    {
        var ds = new Finto();
        var (db, svc, id) = Setup(2, ds, StatoContratto.Firmato, "env-1");
        await svc.Forza(id, 4, "ok", "mario");
        Assert.Empty(ds.Annullati);
        Assert.Equal("env-1", db.Incidenti.Single().DocuSignEnvelopeId);
    }
}
