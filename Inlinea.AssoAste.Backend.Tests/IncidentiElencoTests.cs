using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests;

public class IncidentiElencoTests
{
    // 5 pratiche: A (importata, ticket CRM CAS-00010, Numero 900), B (Numero 12), C, D, E con date di creazione crescenti.
    static AssoAsteDbContext Db()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Database.EnsureCreated();
        Incident P(string cognome, int stato, long numero, int giorni, string? assegnato = null, string? ticket = null, string? titolo = null)
        {
            var c = new Contatto { Cognome = cognome, Nome = "N", Email = $"{cognome.ToLower()}@example.com" };
            var i = new Incident { ContattoId = c.Id, StatoId = stato, Numero = numero, TicketNumberCrm = ticket, Titolo = titolo ?? cognome,
                CreatoIl = new DateTime(2026, 1, 1).AddDays(giorni) };
            if (assegnato is not null) i.Assegnatari.Add(new IncidentAssegnatario { IncidentId = i.Id, Account = assegnato });
            db.AddRange(c, i);
            return i;
        }
        P("Rossi", 2, 900, 1, "DOM\\mario", ticket: "CAS-00010-ABC123");
        P("Bianchi", 3, 12, 2, "DOM\\mario");
        P("Verdi", 2, 13, 3, "DOM\\luigi");
        P("Neri", 4, 14, 4, titolo: "Bollo digitale");
        P("Abate", 6, 15, 5);
        db.UtentiApp.Add(new UtenteApp { Account = "DOM\\Mario", NomeVisualizzato = "Mario Rossi" });
        db.SaveChanges();
        return db;
    }

    static Task<RisultatoElenco> Elenco(AssoAsteDbContext db, string? sort = null, int? statoId = null, string? q = null, string? assegnatoA = null, string? me = "DOM\\mario") =>
        IncidentiElenco.ElencoAsync(db, new FiltroElenco(statoId, q, assegnatoA, sort, 1, 25), me, default);

    static string[] Cognomi(RisultatoElenco r) => r.Items.Select(i => i.Contatto.Split(' ')[0]).ToArray();
    static string? Primo(RigaElenco r) => r.Assegnatari.FirstOrDefault()?.Account;

    /// <summary>Aggiunge luigi alla pratica Bianchi (già di mario).</summary>
    static AssoAsteDbContext DbConCondivisa()
    {
        var db = Db();
        db.IncidentAssegnatari.Add(new IncidentAssegnatario { IncidentId = db.Incidenti.Single(i => i.Numero == 12).Id, Account = "DOM\\luigi" });
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task Predefinito_OrdinaPerCreatoIlDecrescente() =>
        Assert.Equal(["Abate", "Neri", "Verdi", "Bianchi", "Rossi"], Cognomi(await Elenco(Db())));

    [Fact]
    public async Task SortNumero_OrdinaPerNumeroMostrato() =>
        // CAS-00010-… (Numero 900) prima di CAS-00012: conta il numero mostrato, non Numero
        Assert.Equal(["CAS-00010-ABC123", "CAS-00012", "CAS-00013", "CAS-00014", "CAS-00015"], (await Elenco(Db(), "numero")).Items.Select(i => i.Ticket));

    [Fact]
    public async Task SortMenoNumero_Decrescente() =>
        Assert.Equal("CAS-00015", (await Elenco(Db(), "-numero")).Items[0].Ticket);

    [Fact]
    public async Task SortCliente() =>
        Assert.Equal(["Abate", "Bianchi", "Neri", "Rossi", "Verdi"], Cognomi(await Elenco(Db(), "cliente")));

    [Fact]
    public async Task SortStato() =>
        Assert.Equal([2, 2, 3, 4, 6], (await Elenco(Db(), "stato")).Items.Select(i => i.StatoId));

    [Fact]
    public async Task SortAssegnato_NonAssegnateInFondo()
    {
        var su = await Elenco(Db(), "assegnato");
        Assert.Equal(["DOM\\luigi", "DOM\\mario", "DOM\\mario", null, null], su.Items.Select(Primo));
        var giu = await Elenco(Db(), "-assegnato");
        Assert.Equal(["DOM\\mario", "DOM\\mario", "DOM\\luigi", null, null], giu.Items.Select(Primo));
    }

    [Fact]
    public async Task SortAssegnato_PiuAssegnati_UsaIlPrimoNome()
    {
        // Bianchi (mario + luigi) ha chiave "DOM\luigi" (account senza nome < "Mario Rossi"), pari a Verdi: a parità vince la più recente
        Assert.Equal(["Verdi", "Bianchi", "Rossi", "Abate", "Neri"], Cognomi(await Elenco(DbConCondivisa(), "assegnato")));
    }

    [Fact]
    public async Task DueAssegnatari_UnaRiga_ContaPerEntrambi()
    {
        var db = DbConCondivisa();
        Assert.Equal(5, (await Elenco(db)).Total);
        Assert.Equal(["Verdi", "Bianchi"], Cognomi(await Elenco(db, assegnatoA: "DOM\\luigi")));
        Assert.Equal(["Bianchi", "Rossi"], Cognomi(await Elenco(db, assegnatoA: "DOM\\mario")));
        Assert.Equal(2, (await Elenco(db, me: "DOM\\luigi")).Conteggi.Mie);
        Assert.Equal(2, (await Elenco(db, me: "DOM\\mario")).Conteggi.Mie);
    }

    [Fact]
    public async Task SortSconosciuto_Predefinito() =>
        Assert.Equal(["Abate", "Neri", "Verdi", "Bianchi", "Rossi"], Cognomi(await Elenco(Db(), "boh")));

    [Fact]
    public async Task AssegnatoAMe_UsaAccountCorrente() =>
        Assert.Equal(["Bianchi", "Rossi"], Cognomi(await Elenco(Db(), assegnatoA: "me", me: "DOM\\MARIO")));

    [Fact]
    public async Task AssegnatoAMe_SenzaUtente_Nessuna() =>
        Assert.Empty((await Elenco(Db(), assegnatoA: "me", me: null)).Items);

    [Fact]
    public async Task AssegnatoAAccount_Filtra() =>
        Assert.Equal(["Verdi"], Cognomi(await Elenco(Db(), assegnatoA: "DOM\\luigi")));

    [Fact]
    public async Task Conteggi_IgnoranoStatoMaRispettanoQ()
    {
        var r = await Elenco(Db(), statoId: 2);
        Assert.Equal(2, r.Total);
        Assert.Equal(5, r.Conteggi.Tutte);
        Assert.Equal(2, r.Conteggi.PerStato.Single(s => s.StatoId == 2).N);
        Assert.Equal(1, r.Conteggi.PerStato.Single(s => s.StatoId == 6).N);

        var conQ = await Elenco(Db(), statoId: 2, q: "Rossi");
        Assert.Equal(1, conQ.Conteggi.Tutte);
        Assert.Equal(1, conQ.Conteggi.PerStato.Single(s => s.StatoId == 2).N);
        Assert.DoesNotContain(conQ.Conteggi.PerStato, s => s.StatoId == 6);
    }

    [Fact]
    public async Task ConteggioMie_IgnoraFiltroAssegnato()
    {
        var r = await Elenco(Db(), assegnatoA: "DOM\\luigi");
        Assert.Equal(1, r.Conteggi.Tutte);
        Assert.Equal(2, r.Conteggi.Mie);
    }

    [Fact]
    public async Task Righe_RiportanoEmailEAssegnatari()
    {
        var r = await Elenco(DbConCondivisa(), "numero");
        Assert.Equal("rossi@example.com", r.Items[0].Email);
        Assert.Equal([new Assegnatario("DOM\\mario", "Mario Rossi")], r.Items[0].Assegnatari); // nome da UtenteApp, account con maiuscole diverse
        // più assegnatari ordinati per nome; senza UtenteApp il nome è la parte dopo "\"
        Assert.Equal([new Assegnatario("DOM\\luigi", "luigi"), new Assegnatario("DOM\\mario", "Mario Rossi")], r.Items[1].Assegnatari);
        Assert.Empty(r.Items.Single(i => i.Ticket == "CAS-00014").Assegnatari);
    }

    [Fact]
    public async Task Righe_CreatoIlInUtc()
    {
        // SQL Server restituisce datetime2 con Kind=Unspecified: senza "Z" nel JSON il browser lo leggerebbe come ora locale.
        var db = Db();
        foreach (var i in db.Incidenti) i.CreatoIl = DateTime.SpecifyKind(i.CreatoIl, DateTimeKind.Unspecified);
        db.SaveChanges();
        Assert.All((await Elenco(db)).Items, r => Assert.Equal(DateTimeKind.Utc, r.CreatoIl.Kind));
    }

    [Fact]
    public async Task Assegnatari_DistintiOrdinatiPerNome()
    {
        var a = await IncidentiElenco.AssegnatariAsync(Db(), default);
        Assert.Equal([new Assegnatario("DOM\\luigi", "luigi"), new Assegnatario("DOM\\mario", "Mario Rossi")], a);
    }
}
