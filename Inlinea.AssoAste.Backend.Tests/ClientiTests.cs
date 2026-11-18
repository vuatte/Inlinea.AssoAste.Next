using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Clienti;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class ClientiTests
{
    static AssoAsteDbContext Db() =>
        new(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    static ClienteRequest R(string? cognome = "Rossi", string? email = "m@x.it", string? pec = null, string? nome = "Mario", string? ragione = null) =>
        new(nome, cognome, ragione, null, null, null, email, pec, null, null, null, null, null, null, null, true);

    [Fact]
    public async Task Scheda_ContattoInesistente_Null()
    {
        using var db = Db();
        Assert.Null(await ClientiEndpoints.SchedaAsync(db, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Scheda_RichiesteDelContatto_OrdinateRecentiPrima()
    {
        using var db = Db();
        var c = new Contatto { Cognome = "Rossi" };
        var altro = new Contatto { Cognome = "Bianchi" };
        db.Stati.Add(new StatoIncident { Id = 1, Codice = "Nuova", Nome = "Nuova" });
        db.Contatti.AddRange(c, altro);
        Incident vecchia = new() { ContattoId = c.Id, StatoId = 1, Numero = 1, CreatoIl = new DateTime(2026, 1, 1) },
                 nuova = new() { ContattoId = c.Id, StatoId = 1, Numero = 2, CreatoIl = new DateTime(2026, 6, 1) };
        db.Incidenti.AddRange(vecchia, nuova, new Incident { ContattoId = altro.Id, StatoId = 1, Numero = 3 });
        db.SaveChanges();

        var s = await ClientiEndpoints.SchedaAsync(db, c.Id, default);

        Assert.Equal([nuova.Id, vecchia.Id], s!.Richieste.Select(r => r.Id));
        Assert.Equal("Nuova", s.Richieste[0].Stato);
    }

    [Fact]
    public async Task Scheda_SenzaGlobalId_AreaPersonaleNonPresente()
    {
        using var db = Db();
        var c = new Contatto { Cognome = "Rossi" };
        db.Contatti.Add(c);
        db.SaveChanges();

        var a = (await ClientiEndpoints.SchedaAsync(db, c.Id, default))!.AreaPersonale;

        Assert.True(a.Disponibile);
        Assert.False(a.Presente);
    }

    [Fact]
    public async Task Scheda_ConAnagrafica_AreaPersonalePresente()
    {
        using var db = Db();
        var g = Guid.NewGuid();
        var c = new Contatto { Cognome = "Rossi", AnagraficaGlobalId = g };
        db.Contatti.Add(c);
        db.AnagraficheLegacy.Add(new AnagraficaLegacy { Id = 7, GlobalId = g, Username = "mrossi", Attivo = true });
        db.SaveChanges();

        var a = (await ClientiEndpoints.SchedaAsync(db, c.Id, default))!.AreaPersonale;

        Assert.True(a.Presente);
        Assert.Equal("mrossi", a.Username);
        Assert.True(a.Attivo);
    }

    [Fact]
    public void Applica_NonTocca_IdLegacyEGlobalId_E_NormalizzaVuoti()
    {
        Guid id = Guid.NewGuid(), crm = Guid.NewGuid(), g = Guid.NewGuid();
        var c = new Contatto { Id = id, LegacyCrmId = crm, AnagraficaGlobalId = g, Email = "old@x.it" };

        ClientiEndpoints.Applica(c, R(email: "  ", nome: " Mario "));

        Assert.Null(c.Email);
        Assert.Equal("Mario", c.Nome);
        Assert.Equal((id, crm, g), (c.Id, c.LegacyCrmId!.Value, c.AnagraficaGlobalId!.Value));
    }

    [Fact]
    public void Valida_Corretta_Null()
    {
        Assert.Null(ClientiEndpoints.Valida(R()));
        Assert.Null(ClientiEndpoints.Valida(R(cognome: null, ragione: "Acme srl", email: null)));
    }

    [Fact]
    public void Valida_EmailMalformata_Errore()
    {
        Assert.NotNull(ClientiEndpoints.Valida(R(email: "pippo")));
        Assert.NotNull(ClientiEndpoints.Valida(R(pec: "pippo")));
        Assert.NotNull(ClientiEndpoints.Valida(R(email: "Mario Rossi <m@x.it>"))); // il sito cerca per uguaglianza esatta
        Assert.NotNull(ClientiEndpoints.Valida(R(email: "a@b")));
    }

    [Fact]
    public void Valida_SenzaCognomeNeRagioneSociale_Ammesso() =>
        Assert.Null(ClientiEndpoints.Valida(R(cognome: " ", ragione: null))); // contatti CRM con solo il nome restano salvabili

    [Fact]
    public void Permessi_ClientiInPerUtente()
    {
        Assert.Contains(Permessi.ClientiVisualizza, Permessi.PerUtente);
        Assert.Contains(Permessi.ClientiModifica, Permessi.PerUtente);
    }
}
