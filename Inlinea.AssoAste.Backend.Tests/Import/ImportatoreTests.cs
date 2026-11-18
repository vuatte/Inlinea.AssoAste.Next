using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Storage;
using Inlinea.AssoAste.Import;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Tests.Import;

public class ImportatoreTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "import-test-" + Guid.NewGuid().ToString("N"));
    readonly string _nomeDb = Guid.NewGuid().ToString();
    static readonly Uri Sandbox = new("https://inlinea-sandbox.crm4.dynamics.com");
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    const string Contatto = "22222222-2222-2222-2222-222222222222", Caso = "11111111-1111-1111-1111-111111111111";
    const string Prodotto = "d472ff77-861c-f111-8342-000d3ab84aaa";

    sealed class FonteFinta : IFonteCrm
    {
        public Dictionary<string, List<string>> Dati { get; } = new();
        public List<string> Letture { get; } = [];
        public async IAsyncEnumerable<JsonElement> Leggi(string entitySet, string query, [EnumeratorCancellation] CancellationToken ct)
        {
            Letture.Add(entitySet);
            await Task.Yield();
            foreach (var j in Dati.GetValueOrDefault(entitySet) ?? []) yield return JsonDocument.Parse(j).RootElement.Clone();
        }
    }

    static FonteFinta Crm(string? cellulare = "333", string contattoCaso = Contatto)
    {
        var f = new FonteFinta();
        f.Dati["products"] = [$$"""{"productid":"{{Prodotto}}","name":"Analisi","_parentproductid_value":"f7f875a0-f841-f011-877a-7c1e5277c7eb","productstructure":1,"price":250.0,"statecode":0}"""];
        f.Dati["contacts"] = [$$"""{"contactid":"{{Contatto}}","firstname":"Mario","lastname":"Rossi","mobilephone":{{(cellulare is null ? "null" : $"\"{cellulare}\"")}},"statecode":0}"""];
        f.Dati["incidents"] =
        [
            $$"""{"incidentid":"{{Caso}}","ticketnumber":"CAS-01384-C4H1H3","statecode":0,"_customerid_value":"{{contattoCaso}}","var_contratto":806350002,"var_pagamento":806350002,"createdon":"2026-01-02T10:00:00Z"}""",
            $$"""{"incidentid":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","ticketnumber":"CAS-01385-X","statecode":0,"_customerid_value":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","createdon":"2026-01-02T10:00:00Z"}""",
        ];
        f.Dati["var_case_products"] = [$$"""{"var_case_productid":"55555555-5555-5555-5555-555555555555","_var_caseid_value":"{{Caso}}","_var_productid_value":"{{Prodotto}}","var_prezzo":250.0,"var_ivapercentuale":22.0,"var_sconto":0,"var_quantita":1}"""];
        f.Dati["var_preistruttorias"] = [$$"""{"var_preistruttoriaid":"66666666-6666-6666-6666-666666666666","_var_casoid_value":"{{Caso}}","var_preistruttoriacompletata":true}"""];
        f.Dati["var_offerentes"] = [$$"""{"var_offerenteid":"77777777-7777-7777-7777-777777777777","_var_casoid_value":"{{Caso}}"}"""];
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("pdf finto"));
        f.Dati["annotations"] = [$$"""{"annotationid":"88888888-8888-8888-8888-888888888888","_objectid_value":"{{Caso}}","subject":"Contratto","notetext":"t","isdocument":true,"filename":"c.pdf","mimetype":"application/pdf","documentbody":"{{b64}}","createdon":"2026-02-03T08:00:00Z"}"""];
        return f;
    }

    AssoAsteDbContext Db()
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(_nomeDb).Options);
        db.Database.EnsureCreated();
        return db;
    }

    async Task<Riepilogo> Importa(FonteFinta crm, bool prova = false, Uri? origine = null)
    {
        using var db = Db();
        return await new Importatore(db, crm, new FileSystemAllegatoStorage(_radice), origine ?? Sandbox, prova).Esegui(default);
    }

    [Fact]
    public async Task Bundle_ImportaIComponenti_ScartaQuelliSenzaProdotto()
    {
        const string bundle = "3a8b4104-921c-f111-8342-000d3ab84aaa";
        var crm = Crm();
        crm.Dati["products"].Add($$"""{"productid":"{{bundle}}","name":"Pacchetto","productstructure":3,"price":200.0,"statecode":0}""");
        crm.Dati["productassociations"] =
        [
            $$"""{"productassociationid":"c0000000-0000-0000-0000-000000000001","_productid_value":"{{bundle}}","_associatedproduct_value":"{{Prodotto}}","quantity":2.0,"statecode":0}""",
            $$"""{"productassociationid":"c0000000-0000-0000-0000-000000000002","_productid_value":"{{bundle}}","_associatedproduct_value":"99999999-0000-0000-0000-000000000000","quantity":1.0,"statecode":0}""",
        ];
        var r = await Importa(crm);
        using var db = Db();
        var c = await db.ProdottiComponenti.SingleAsync();
        Assert.Equal((Guid.Parse(bundle), Guid.Parse(Prodotto), 2), (c.BundleId, c.ComponenteId, c.Quantita));
        Assert.Contains(r["productassociations"].Scartati, s => s.Motivo.Contains("componente"));
    }

    [Fact]
    public async Task PrimoLancio_ImportaTutto()
    {
        var r = await Importa(Crm());
        using var db = Db();
        Assert.Equal(1, await db.Prodotti.CountAsync());
        Assert.Equal(1, await db.Contatti.CountAsync());
        var caso = await db.Incidenti.SingleAsync();
        Assert.Equal(Guid.Parse(Caso), caso.Id);
        Assert.Equal(4, caso.StatoId); // firmato + pagato + preistruttoria completata
        Assert.Equal(1, await db.Set<IncidentRiga>().CountAsync());
        Assert.Equal(1, await db.Preistruttorie.CountAsync());
        Assert.Equal(1, await db.Set<Offerente>().CountAsync());
        Assert.Single(await db.Attivita.Where(a => a.Tipo == TipoAttivita.Sistema).ToListAsync());
        var nota = await db.Attivita.Include(a => a.Allegati).SingleAsync(a => a.Tipo == TipoAttivita.Nota);
        Assert.Equal("pdf finto", File.ReadAllText(Path.Combine(_radice, Assert.Single(nota.Allegati).Percorso)));
        Assert.Equal(1, r["incidents"].Creati);
    }

    [Fact]
    public async Task SecondoLancioIdentico_NessunaCreazione_NessunDuplicato()
    {
        await Importa(Crm());
        var r = await Importa(Crm());
        Assert.All(r.PerEntita.Values, c => Assert.Equal(0, c.Creati));
        using var db = Db();
        Assert.Equal(1, await db.Incidenti.CountAsync());
        Assert.Single(await db.Attivita.Where(a => a.Tipo == TipoAttivita.Sistema).ToListAsync());
        Assert.Single(Directory.GetFiles(_radice, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task CampoSvuotatoNelCrm_SvuotatoNelDb()
    {
        await Importa(Crm(cellulare: "333"));
        await Importa(Crm(cellulare: null));
        using var db = Db();
        Assert.Null((await db.Contatti.SingleAsync()).Cellulare);
    }

    [Fact]
    public async Task RichiestaConContattoInesistente_Scartata_AltreImportate()
    {
        var r = await Importa(Crm());
        Assert.Contains(r["incidents"].Scartati, s => s.Id == Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        Assert.True(r.HaErrori);
        using var db = Db();
        Assert.Equal(Guid.Parse(Caso), (await db.Incidenti.SingleAsync()).Id);
    }

    [Fact]
    public async Task RichiestaConClienteAzienda_Importata()
    {
        var crm = Crm();
        crm.Dati["accounts"] = ["""{"accountid":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","name":"ACME srl","statecode":0}"""];
        var r = await Importa(crm);
        Assert.Empty(r["incidents"].Scartati);
        using var db = Db();
        Assert.Equal("ACME srl", (await db.Contatti.SingleAsync(c => c.Id == Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"))).RagioneSociale);
        Assert.Equal(2, await db.Incidenti.CountAsync());
    }

    [Fact]
    public async Task ContattiEAziende_SecondoLancio_NessunFalsoSoloNelNuovoDb()
    {
        FonteFinta ConAziende() { var c = Crm(); c.Dati["accounts"] = ["""{"accountid":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","name":"ACME srl","statecode":0}"""]; return c; }
        await Importa(ConAziende());
        var r = await Importa(ConAziende());
        Assert.Empty(r.SoloNelNuovoDb);
    }

    const string PreA = "66666666-6666-6666-6666-666666666666", PreB = "67676767-6767-6767-6767-676767676767";

    static FonteFinta DuePreistruttorie(string? collegata)
    {
        var f = Crm();
        f.Dati["incidents"] = [$$"""{"incidentid":"{{Caso}}","ticketnumber":"CAS-01384-C4H1H3","statecode":0,"_customerid_value":"{{Contatto}}","createdon":"2026-01-02T10:00:00Z","_var_preistruttoriaid_value":{{(collegata is null ? "null" : $"\"{collegata}\"")}}}"""];
        f.Dati["var_preistruttorias"] =
        [
            $$"""{"var_preistruttoriaid":"{{PreA}}","_var_casoid_value":"{{Caso}}","var_preistruttoriacompletata":false}""",
            $$"""{"var_preistruttoriaid":"{{PreB}}","_var_casoid_value":"{{Caso}}","var_preistruttoriacompletata":true}""",
        ];
        return f;
    }

    [Fact]
    public async Task DuePreistruttoriePerRichiesta_TieneQuellaCollegataDallaRichiesta_SegnalaLAltra()
    {
        var r = await Importa(DuePreistruttorie(collegata: PreB));
        Assert.Contains(r["var_preistruttorias"].Scartati, s => s.Id == Guid.Parse(PreA));
        using var db = Db();
        Assert.Equal(Guid.Parse(PreB), (await db.Preistruttorie.SingleAsync()).Id);
    }

    [Fact]
    public async Task DuePreistruttorieSenzaCollegamento_TieneLaPrima_SegnalaLaSeconda()
    {
        var r = await Importa(DuePreistruttorie(collegata: null));
        Assert.Contains(r["var_preistruttorias"].Scartati, s => s.Id == Guid.Parse(PreB));
        using var db = Db();
        Assert.Equal(Guid.Parse(PreA), (await db.Preistruttorie.SingleAsync()).Id);
    }

    [Fact]
    public async Task PreistruttoriaIndicataDiAltraRichiesta_TieneQuellaPropria()
    {
        var f = Crm();
        // La richiesta indica (per errore nel CRM) una preistruttoria che appartiene a un'altra richiesta.
        f.Dati["incidents"] = [$$"""{"incidentid":"{{Caso}}","ticketnumber":"CAS-01384-C4H1H3","statecode":0,"_customerid_value":"{{Contatto}}","var_contratto":806350002,"var_pagamento":806350002,"createdon":"2026-01-02T10:00:00Z","_var_preistruttoriaid_value":"{{PreB}}"}"""];
        f.Dati["var_preistruttorias"] =
        [
            $$"""{"var_preistruttoriaid":"{{PreA}}","_var_casoid_value":"{{Caso}}","var_preistruttoriacompletata":true}""",
            $$"""{"var_preistruttoriaid":"{{PreB}}","_var_casoid_value":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","var_preistruttoriacompletata":false}""",
        ];
        await Importa(f);
        using var db = Db();
        Assert.Equal(Guid.Parse(PreA), (await db.Preistruttorie.SingleAsync(p => p.IncidentId == Guid.Parse(Caso))).Id);
        Assert.Equal(4, (await db.Incidenti.SingleAsync(i => i.Id == Guid.Parse(Caso))).StatoId); // completata → In lavorazione
    }

    [Fact]
    public async Task RigaConProdottoInesistente_Scartata()
    {
        var f = Crm();
        f.Dati["var_case_products"] = [$$"""{"var_case_productid":"55555555-5555-5555-5555-555555555555","_var_caseid_value":"{{Caso}}","_var_productid_value":"99999999-0000-0000-0000-000000000000","var_prezzo":1.0,"var_ivapercentuale":22.0,"var_sconto":0,"var_quantita":1}"""];
        var r = await Importa(f);
        Assert.Contains(r["var_case_products"].Scartati, s => s.Motivo.Contains("prodotto"));
        using var db = Db();
        Assert.Equal(0, await db.IncidentRighe.CountAsync());
        Assert.Equal(1, await db.Incidenti.CountAsync()); // il resto prosegue
    }

    [Fact]
    public async Task Prova_NonScriveNulla()
    {
        var r = await Importa(Crm(), prova: true);
        Assert.Equal(1, r["contacts"].Letti);
        Assert.Equal(1, r["incidents"].Creati);
        using var db = Db();
        Assert.Equal(0, await db.Contatti.CountAsync());
        Assert.Equal(0, await db.Incidenti.CountAsync());
        Assert.False(Directory.Exists(_radice) && Directory.EnumerateFiles(_radice, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task DbImportatoDaAltraOrganizzazione_Rifiutato_SenzaLetture()
    {
        await Importa(Crm(), origine: new Uri("https://altra.crm4.dynamics.com"));
        var crm = Crm();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Importa(crm));
        Assert.Empty(crm.Letture);
    }

    [Fact]
    public async Task ContattoCreatoNelNuovoSistema_Intatto()
    {
        var nativo = new Backend.Data.Contatto { Nome = "Nativo" };
        using (var db = Db()) { db.Contatti.Add(nativo); await db.SaveChangesAsync(); }
        var r = await Importa(Crm());
        using var db2 = Db();
        Assert.Equal("Nativo", (await db2.Contatti.SingleAsync(c => c.Id == nativo.Id)).Nome);
        Assert.DoesNotContain(r.SoloNelNuovoDb, s => s.Id == nativo.Id);
    }
}
