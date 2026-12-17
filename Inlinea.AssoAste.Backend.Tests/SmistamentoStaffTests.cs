using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Notifiche;

namespace Inlinea.AssoAste.Backend.Tests;

public class SmistamentoStaffTests
{
    static Prodotto P(string nome, bool bollo = false) => new() { Nome = nome, Prezzo = 1, BolloDigitale = bollo };
    static DestinatarioStaff D(string email, bool attivo = true) => new() { Nome = email, Email = email, Attivo = attivo };

    /// <summary>Richiesta con una riga per prodotto (ProdottoId null per i nomi senza prodotto); collegamenti prodotto → destinatari.</summary>
    static async Task<(AssoAsteDbContext, Guid)> Setup(IEnumerable<(Prodotto?, string)> righe, params (Prodotto, DestinatarioStaff)[] link)
    {
        var db = AcquistoTests.Db();
        var contatto = new Contatto { Nome = "M", Cognome = "R", Email = "m@x.it" };
        var i = new Incident { ContattoId = contatto.Id, StatoId = 1 };
        foreach (var (p, nome) in righe) i.Righe.Add(new IncidentRiga { IncidentId = i.Id, ProdottoId = p?.Id, Nome = nome });
        db.AddRange(contatto, i);
        db.Prodotti.AddRange(righe.Select(r => r.Item1).Where(p => p is not null).Distinct()!);
        db.DestinatariStaff.AddRange(link.Select(l => l.Item2).Distinct());
        db.ProdottiDestinatariStaff.AddRange(link.Select(l => new ProdottoDestinatarioStaff { ProdottoId = l.Item1.Id, DestinatarioStaffId = l.Item2.Id }));
        await db.SaveChangesAsync();
        return (db, i.Id);
    }

    [Fact]
    public async Task StessiDestinatari_UnSoloGruppo()
    {
        Prodotto a = P("A"), b = P("B"); var comm = D("comm@a.it");
        var (db, id) = await Setup([(a, "A"), (b, "B")], (a, comm), (b, comm));
        var s = await SmistamentoStaff.Calcola(db, id, default);
        var g = Assert.Single(s.Gruppi);
        Assert.Equal(["comm@a.it"], g.Indirizzi);
        Assert.Equal(["A", "B"], g.Righe.Select(r => r.Nome));
    }

    [Fact]
    public async Task DestinatariDiversi_DueGruppi()
    {
        Prodotto a = P("A"), b = P("B"); DestinatarioStaff comm = D("comm@a.it"), vendite = D("Vendite@a.it");
        var (db, id) = await Setup([(a, "A"), (b, "B")], (a, comm), (b, comm), (b, vendite));
        var s = await SmistamentoStaff.Calcola(db, id, default);
        Assert.Equal(2, s.Gruppi.Count);
        Assert.Equal(["comm@a.it", "vendite@a.it"], s.Tutti.Order());
    }

    [Fact]
    public async Task DestinatarioDisattivato_Escluso()
    {
        var a = P("A");
        var (db, id) = await Setup([(a, "A")], (a, D("comm@a.it")), (a, D("x@a.it", false)));
        Assert.Equal(["comm@a.it"], Assert.Single((await SmistamentoStaff.Calcola(db, id, default)).Gruppi).Indirizzi);
    }

    [Fact]
    public async Task RigheScoperte_SegnalateBolloMai()
    {
        Prodotto a = P("A"), c = P("C"), bollo = P("Bollo", true);
        var (db, id) = await Setup([(a, "A"), (c, "C"), (null, "Manuale"), (bollo, "Bollo")], (a, D("comm@a.it")), (bollo, D("b@a.it")));
        var s = await SmistamentoStaff.Calcola(db, id, default);
        Assert.Equal(["C", "Manuale"], s.Scoperte);
        Assert.Equal(["comm@a.it"], s.Tutti);
    }

    [Fact]
    public async Task SegnalaScoperte_ScriveInTimeline()
    {
        var (db, id) = await Setup([]);
        await SmistamentoStaff.SegnalaScoperte(db, id, [], default);
        Assert.Empty(db.Attivita);
        await SmistamentoStaff.SegnalaScoperte(db, id, ["C", "Manuale", "C"], default);
        var a = Assert.Single(db.Attivita);
        Assert.Equal("Notifica allo staff non inviata", a.Oggetto);
        Assert.Contains("C, Manuale", a.Corpo);
        Assert.DoesNotContain("Manuale, C", a.Corpo);
    }

    [Fact]
    public async Task SegnalaScoperte_ConAvviso_ScriveAncheSenzaScoperte()
    {
        var (db, id) = await Setup([]);
        await SmistamentoStaff.SegnalaScoperte(db, id, [], default, avviso: "Importo diverso");
        var a = Assert.Single(db.Attivita);
        Assert.StartsWith("Importo diverso", a.Corpo);
        Assert.Contains("pacchetti della richiesta", a.Corpo);
    }
}
