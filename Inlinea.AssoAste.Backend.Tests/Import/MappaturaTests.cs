using System.Text;
using System.Text.Json;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Import;

namespace Inlinea.AssoAste.Backend.Tests.Import;

// JSON sintetici con i nomi di campo verificati sulla sandbox (spec 2026-11-16 sez. 8bis). Nessun dato reale.
public class MappaturaTests
{
    static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();
    const string Acquirenti = "f7f875a0-f841-f011-877a-7c1e5277c7eb", Venditori = "0ace22ea-ef41-f011-877a-7c1e5277c7eb";
    const string Fmt = "@OData.Community.Display.V1.FormattedValue";
    static readonly Guid Caso = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Prodotto_Acquirente_PrezzoIva22()
    {
        var p = Mappatura.ProdottoDa(J($$"""{"productid":"d472ff77-861c-f111-8342-000d3ab84aaa","name":"Analisi","_parentproductid_value":"{{Acquirenti}}","productstructure":1,"price":250.0,"statecode":0}"""))!;
        Assert.Equal(Guid.Parse("d472ff77-861c-f111-8342-000d3ab84aaa"), p.Id);
        Assert.Equal(p.Id, p.LegacyCrmId);
        Assert.Equal("Analisi", p.Nome);
        Assert.Equal(806350000, p.TipoPacchetto);
        Assert.Equal(250m, p.Prezzo);
        Assert.Equal(22m, p.AliquotaIva);
        Assert.True(p.Attivo);
    }

    [Fact]
    public void Prodotto_PacchettoVenditore_Inattivo()
    {
        var p = Mappatura.ProdottoDa(J($$"""{"productid":"3a8b4104-921c-f111-8342-000d3ab84aaa","name":"Pacchetto","_parentproductid_value":"{{Venditori}}","productstructure":3,"price":1200.0,"statecode":1}"""))!;
        Assert.Equal(806350001, p.TipoPacchetto);
        Assert.False(p.Attivo);
    }

    [Fact]
    public void Prodotto_BolloDigitale_Iva0_SenzaTipo()
    {
        var p = Mappatura.ProdottoDa(J("""{"productid":"018507a9-476a-f111-a826-000d3ab84aaa","name":"Bollo digitale","_parentproductid_value":null,"productstructure":1,"price":16.0,"statecode":0}"""))!;
        Assert.Equal(0m, p.AliquotaIva);
        Assert.Null(p.TipoPacchetto);
        Assert.True(p.BolloDigitale);
        Assert.False(p.RichiedeBollo);
    }

    [Theory]
    [InlineData("1b7d7c8d-1342-f011-877a-7c1e5220dbd0", true)]
    [InlineData("f194757a-891c-f111-8341-000d3ab84eef", true)]
    [InlineData("d472ff77-861c-f111-8342-000d3ab84aaa", false)]
    public void Prodotto_FlagBollo_DaiGuidCrm(string id, bool richiede)
    {
        var p = Mappatura.ProdottoDa(J($$"""{"productid":"{{id}}","name":"Assistenza","_parentproductid_value":"{{Acquirenti}}","productstructure":1,"price":300.0,"statecode":0}"""))!;
        Assert.Equal(richiede, p.RichiedeBollo);
        Assert.False(p.BolloDigitale);
    }

    [Fact]
    public void Componente_QuantitaArrotondata_DisattivatoEscluso()
    {
        const string json = """{"productassociationid":"c0000000-0000-0000-0000-000000000001","_productid_value":"3a8b4104-921c-f111-8342-000d3ab84aaa","_associatedproduct_value":"d472ff77-861c-f111-8342-000d3ab84aaa","quantity":2.0,"statecode":STATO}""";
        var c = Mappatura.ComponenteDa(J(json.Replace("STATO", "0")))!;
        Assert.Equal(c.Id, c.LegacyCrmId);
        Assert.Equal(Guid.Parse("3a8b4104-921c-f111-8342-000d3ab84aaa"), c.BundleId);
        Assert.Equal(Guid.Parse("d472ff77-861c-f111-8342-000d3ab84aaa"), c.ComponenteId);
        Assert.Equal(2, c.Quantita);
        Assert.Null(Mappatura.ComponenteDa(J(json.Replace("STATO", "1"))));
    }

    [Theory]
    [InlineData("""{"productid":"f7f875a0-f841-f011-877a-7c1e5277c7eb","name":"Soluzioni per acquirenti","productstructure":2,"price":null,"statecode":0}""")]
    [InlineData("""{"productid":"0126d4f5-aa43-ec11-8c60-000d3ab875e1","name":"Office 365 Service (sample)","productstructure":1,"price":10.0,"statecode":0}""")]
    public void Prodotto_FamigliaOEsempio_Escluso(string json) => Assert.Null(Mappatura.ProdottoDa(J(json)));

    [Fact]
    public void Contatto_CampiMappati_CampoAssenteResaNull()
    {
        var c = Mappatura.ContattoDa(J("""{"contactid":"22222222-2222-2222-2222-222222222222","firstname":"Mario","lastname":"Rossi","emailaddress1":"m@example.com","mobilephone":null,"statecode":0}"""));
        Assert.Equal(Guid.Parse("22222222-2222-2222-2222-222222222222"), c.Id);
        Assert.Equal(c.Id, c.LegacyCrmId);
        Assert.Equal("Mario", c.Nome);
        Assert.Equal("Rossi", c.Cognome);
        Assert.Equal("m@example.com", c.Email);
        Assert.Null(c.Cellulare);
        Assert.True(c.Attivo);
    }

    [Fact]
    public void Azienda_ComeContatto_ConRagioneSociale()
    {
        var c = Mappatura.AziendaDa(J("""{"accountid":"cccccccc-cccc-cccc-cccc-cccccccccccc","name":"ACME srl","var_vatcode":"01234567890","emailaddress1":"info@example.com","statecode":0}"""));
        Assert.Equal(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), c.Id);
        Assert.Equal(c.Id, c.LegacyCrmId);
        Assert.Equal("ACME srl", c.RagioneSociale);
        Assert.Equal("01234567890", c.PartitaIva);
        Assert.Equal("info@example.com", c.Email);
        Assert.Null(c.Nome);
    }

    [Fact]
    public void Incident_CampiImportati_StatoCalcolato()
    {
        var i = Mappatura.IncidentDa(J($$"""
        {"incidentid":"{{Caso}}","ticketnumber":"CAS-01384-C4H1H3","title":"Titolo","statecode":0,"statuscode":1,
         "createdon":"2026-01-02T10:00:00Z","_customerid_value":"22222222-2222-2222-2222-222222222222",
         "_var_courtid_value":"33333333-3333-3333-3333-333333333333","_var_procedure_typeid_value":"44444444-4444-4444-4444-444444444444",
         "var_contratto":806350002,"var_pagamento":806350002,"var_lavorazioneiniziata":806350000,
         "var_statonotificaconsulente":806350001,"var_firmanamirial":806350001,"var_statofirmanamirial":806350002,"var_tipopacchetto":806350000}
        """), preistruttoriaCompletata: true);
        Assert.Equal(Caso, i.Id);
        Assert.Equal(Caso, i.LegacyCrmId);
        Assert.Equal("CAS-01384-C4H1H3", i.TicketNumberCrm);
        Assert.Equal("Titolo", i.Titolo);
        Assert.Equal(Guid.Parse("22222222-2222-2222-2222-222222222222"), i.ContattoId);
        Assert.Equal(Guid.Parse("33333333-3333-3333-3333-333333333333"), i.TribunaleId);
        Assert.Equal(Guid.Parse("44444444-4444-4444-4444-444444444444"), i.TipoProceduraId);
        Assert.Equal(new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc), i.CreatoIl.ToUniversalTime());
        Assert.Equal(StatoContratto.Firmato, i.Contratto);
        Assert.Equal(StatoNotifica.Inviata, i.NotificaConsulente);
        Assert.Equal(TipoFirmaNamirial.TriennaleSpidCie, i.FirmaNamirial);
        Assert.Equal(StatoNotifica.Errore, i.StatoFirmaNamirial);
        Assert.Equal(806350000, i.TipoPacchetto);
        Assert.Equal(4, i.StatoId);
        Assert.Equal(0, i.Numero);
    }

    [Fact]
    public void Incident_LavorazioneIniziataSi_Stato5()
    {
        var i = Mappatura.IncidentDa(J($$"""{"incidentid":"{{Caso}}","statecode":0,"_customerid_value":"22222222-2222-2222-2222-222222222222","var_lavorazioneiniziata":806350001,"createdon":"2026-01-02T10:00:00Z"}"""), null);
        Assert.Equal(5, i.StatoId);
    }

    [Fact]
    public void Riga_ValoriCopiatiTaliEQuali()
    {
        var r = Mappatura.RigaDa(J($$"""
        {"var_case_productid":"55555555-5555-5555-5555-555555555555","_var_caseid_value":"{{Caso}}",
         "_var_productid_value":"d472ff77-861c-f111-8342-000d3ab84aaa","_var_productid_value{{Fmt}}":"Analisi",
         "var_prezzo":199.5,"var_ivapercentuale":10.0,"var_sconto":5,"var_quantita":2}
        """));
        Assert.Equal(Guid.Parse("55555555-5555-5555-5555-555555555555"), r.Id);
        Assert.Equal(r.Id, r.LegacyCrmId);
        Assert.Equal(Caso, r.IncidentId);
        Assert.Equal(Guid.Parse("d472ff77-861c-f111-8342-000d3ab84aaa"), r.ProdottoId);
        Assert.Equal("Analisi", r.Nome);
        Assert.Equal(199.5m, r.Prezzo);
        Assert.Equal(10m, r.AliquotaIva);
        Assert.Equal(5m, r.Sconto);
        Assert.Equal(2, r.Quantita);
    }

    [Fact]
    public void Preistruttoria_CollegataAlCaso_Completata()
    {
        var p = Mappatura.PreistruttoriaDa(J($$"""{"var_preistruttoriaid":"66666666-6666-6666-6666-666666666666","_var_casoid_value":"{{Caso}}","var_preistruttoriacompletata":true}"""));
        Assert.Equal(Guid.Parse("66666666-6666-6666-6666-666666666666"), p.Id);
        Assert.Equal(p.Id, p.LegacyCrmId);
        Assert.Equal(Caso, p.IncidentId);
        Assert.True(p.Completata);
    }

    [Fact]
    public void Offerente_CollegatoAlCaso()
    {
        var o = Mappatura.OfferenteDa(J($$"""{"var_offerenteid":"77777777-7777-7777-7777-777777777777","_var_casoid_value":"{{Caso}}"}"""));
        Assert.Equal(Guid.Parse("77777777-7777-7777-7777-777777777777"), o.Id);
        Assert.Equal(o.Id, o.LegacyCrmId);
        Assert.Equal(Caso, o.IncidentId);
    }

    [Fact]
    public void Nota_ConDocumento()
    {
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("pdf finto"));
        var (a, f) = Mappatura.NotaDa(J($$"""
        {"annotationid":"88888888-8888-8888-8888-888888888888","_objectid_value":"{{Caso}}","subject":"Contratto firmato","notetext":"testo",
         "isdocument":true,"filename":"contratto.pdf","mimetype":"application/pdf","documentbody":"{{b64}}",
         "createdon":"2026-02-03T08:00:00Z","_createdby_value":"99999999-9999-9999-9999-999999999999","_createdby_value{{Fmt}}":"Staff Uno"}
        """));
        Assert.Equal(Guid.Parse("88888888-8888-8888-8888-888888888888"), a.Id);
        Assert.Equal(a.Id, a.LegacyCrmId);
        Assert.Equal(Caso, a.IncidentId);
        Assert.Equal(TipoAttivita.Nota, a.Tipo);
        Assert.Equal(OrigineAttivita.ImportCrm, a.Origine);
        Assert.Equal("Contratto firmato", a.Oggetto);
        Assert.Equal("testo", a.Corpo);
        Assert.Equal("Staff Uno", a.Autore);
        Assert.Equal(new DateTime(2026, 2, 3, 8, 0, 0, DateTimeKind.Utc), a.Data.ToUniversalTime());
        Assert.NotNull(f);
        Assert.Equal("contratto.pdf", f!.NomeFile);
        Assert.Equal("application/pdf", f.Mime);
        Assert.Equal("pdf finto", Encoding.UTF8.GetString(f.Contenuto));
    }

    [Fact]
    public void Nota_SenzaDocumento_NessunFile()
    {
        var (_, f) = Mappatura.NotaDa(J($$"""{"annotationid":"88888888-8888-8888-8888-888888888888","_objectid_value":"{{Caso}}","subject":"MAIL: x","notetext":"y","isdocument":false,"createdon":"2026-02-03T08:00:00Z"}"""));
        Assert.Null(f);
    }
}
