using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.PreistruttoriaOfferenti;

/// <summary>Contratto JSON identico a Inlinea.AssoAste.BL.CRM.Preistruttoria.</summary>
public class PreistruttoriaDto
{
    [JsonPropertyName("var_preistruttoriaid")] public Guid? Id { get; set; }
    [JsonPropertyName("var_name")] public string? Name { get; set; }
    [JsonPropertyName("statecode")] public int? StateCode { get; set; }
    [JsonPropertyName("statuscode")] public int? StatusCode { get; set; }
    [JsonPropertyName("var_casoid@odata.bind")] public string? CasoBind { get; set; }
    [JsonPropertyName("_var_casoid_value")] public Guid? CasoIdValue { get; set; }
    [JsonPropertyName("var_note")] public string? Note { get; set; }
    [JsonPropertyName("var_preistruttoriacompletata")] public bool? Completata { get; set; }

    [JsonPropertyName("var_nprovvedimentodelgiudice")] public string? NProvvedimentoDelGiudice { get; set; }
    [JsonPropertyName("var_dataprovvedimentodelgiudice")] public string? DataProvvedimentoDelGiudice { get; set; }
    [JsonPropertyName("var_npermessodisoggiorno")] public string? NPermessoDiSoggiorno { get; set; }
    [JsonPropertyName("var_pagamentomarcadabollo")] public bool? PagamentoMarcaDaBollo { get; set; }
    [JsonPropertyName("var_versamentodellacauzione")] public bool? VersamentoDellaCauzione { get; set; }

    [JsonPropertyName("var_ndocumentodiidentitadelconiuge")] public string? NDocumentoIdentitaConiuge { get; set; }
    [JsonPropertyName("var_ncodicefiscaledelconiuge")] public string? NCodiceFiscaleConiuge { get; set; }
    [JsonPropertyName("var_ndocumentodiidentitafirmatario")] public string? NDocumentoIdentitaFirmatario { get; set; }
    [JsonPropertyName("var_ncodicefiscaledelfirmatario")] public string? NCodiceFiscaleFirmatario { get; set; }
    [JsonPropertyName("var_ndocumentodiidentitadellofferente")] public string? NDocumentoIdentitaOfferente { get; set; }
    [JsonPropertyName("var_ncodicefiscaledellofferente")] public string? NCodiceFiscaleOfferente { get; set; }
    [JsonPropertyName("var_ndocumentopoteriofferente")] public string? NDocumentoPoteriOfferente { get; set; }
    [JsonPropertyName("var_tipologiadocumentopoteriofferente")] public string? TipologiaDocumentoPoteriOfferente { get; set; }

    [JsonPropertyName("var_nrepertoriodellaprocuraspeciale")] public string? NRepertorioProcuraSpeciale { get; set; }
    [JsonPropertyName("var_datarilasciodellaprocuraspeciale")] public string? DataRilascioProcuraSpeciale { get; set; }
    [JsonPropertyName("var_nomenotaiodellaprocuraspeciale")] public string? NomeNotaioProcuraSpeciale { get; set; }
    [JsonPropertyName("var_nprocuraspecialenotarilealsottoscrittore")] public string? NProcuraSpecialeNotarileAlSottoscrittore { get; set; }
    [JsonPropertyName("var_nregistrazioneprocuraspeciale")] public string? NRegistrazioneProcuraSpeciale { get; set; }

    [JsonPropertyName("var_nrepertorioati")] public string? NRepertorioAti { get; set; }
    [JsonPropertyName("var_datarilascioati")] public string? DataRilascioAti { get; set; }
    [JsonPropertyName("var_nomenotaioati")] public string? NomeNotaioAti { get; set; }
    [JsonPropertyName("var_nregistrazioneati")] public string? NRegistrazioneAti { get; set; }

    [JsonPropertyName("var_pec")] public int? Pec { get; set; }
    [JsonPropertyName("var_firmadigitale")] public int? FirmaDigitale { get; set; }
    [JsonPropertyName("var_spidcie")] public int? SpidCie { get; set; }
    [JsonPropertyName("var_richiestadiagevolazionifiscali")] public int? RichiestaAgevolazioniFiscali { get; set; }

    [JsonPropertyName("var_ammontaredelcreditodiimposta")] public decimal? AmmontareCreditoImposta { get; set; }
    [JsonPropertyName("var_percentualediacquistodiciascunofferente")] public decimal? PercentualeAcquistoOfferente { get; set; }
    [JsonPropertyName("var_prezzodiaggiudicazione")] public decimal? PrezzoAggiudicazione { get; set; }
    [JsonPropertyName("var_venditasoggettaaiva")] public int? VenditaSoggettaIva { get; set; }
    [JsonPropertyName("var_agevolazioniprimacasa")] public int? AgevolazioniPrimaCasa { get; set; }
    [JsonPropertyName("var_prezzo_valore")] public int? PrezzoValore { get; set; }
    [JsonPropertyName("var_baseimponibile")] public decimal? BaseImponibile { get; set; }

    [JsonPropertyName("var_data_bonifico")] public DateTime? DataBonifico { get; set; }
    [JsonPropertyName("var_iban_beneficiario")] public string? IbanBeneficiario { get; set; }
    [JsonPropertyName("var_iban_restituzione_cauzione")] public string? IbanRestituzioneCauzione { get; set; }
    [JsonPropertyName("var_iban_versamento_cauzione")] public string? IbanVersamentoCauzione { get; set; }
    [JsonPropertyName("var_importo_cauzione")] public decimal? ImportoCauzione { get; set; }
    [JsonPropertyName("var_numero_cro")] public string? NumeroCro { get; set; }
    [JsonPropertyName("var_prezzo_offerto")] public decimal? PrezzoOfferto { get; set; }
    [JsonPropertyName("var_riferimenti_versamento")] public string? RiferimentiVersamento { get; set; }
    [JsonPropertyName("var_termine_pagamento_saldo")] public DateTime? TerminePagamentoSaldo { get; set; }
    [JsonPropertyName("var_tipo_cartacredito")] public int? TipoCartaCredito { get; set; }
    [JsonPropertyName("var_tipo_deposito_cauzione")] public int? TipoDepositoCauzione { get; set; }
}

/// <summary>Contratto JSON identico a Inlinea.AssoAste.BL.CRM.Offerente.</summary>
public class OfferenteDto
{
    [JsonPropertyName("var_offerenteid")] public Guid? Id { get; set; }
    [JsonPropertyName("var_codice_offerente")] public string? Codice { get; set; }
    [JsonPropertyName("var_casoid@odata.bind")] public string? CasoBind { get; set; }
    [JsonPropertyName("_var_casoid_value")] public Guid? CasoIdValue { get; set; }
    [JsonPropertyName("var_tipo_offerente")] public int? Tipo { get; set; }
    [JsonPropertyName("var_titolo_offerente")] public int? Titolo { get; set; }
    [JsonPropertyName("var_diritto")] public int? Diritto { get; set; }
    [JsonPropertyName("var_quota")] public int? Quota { get; set; }

    [JsonPropertyName("var_nome")] public string? Nome { get; set; }
    [JsonPropertyName("var_cognome")] public string? Cognome { get; set; }
    [JsonPropertyName("var_data_nascita")] public string? DataNascita { get; set; }
    [JsonPropertyName("var_citta_nascita")] public string? CittaNascita { get; set; }
    [JsonPropertyName("var_provincia_nascita")] public string? ProvinciaNascita { get; set; }
    [JsonPropertyName("var_regione_nascita")] public string? RegioneNascita { get; set; }
    [JsonPropertyName("var_nazione_nascita")] public string? NazioneNascita { get; set; }
    [JsonPropertyName("var_codice_fiscale")] public string? CodiceFiscale { get; set; }
    [JsonPropertyName("var_paese_cittadinanza")] public string? PaeseCittadinanza { get; set; }
    [JsonPropertyName("var_denominazione_ragione_sociale")] public string? RagioneSociale { get; set; }
    [JsonPropertyName("var_partita_iva")] public string? PartitaIva { get; set; }

    [JsonPropertyName("var_indirizzo_residenza")] public string? IndirizzoResidenza { get; set; }
    [JsonPropertyName("var_civico_residenza")] public string? CivicoResidenza { get; set; }
    [JsonPropertyName("var_comune_residenza")] public string? ComuneResidenza { get; set; }
    [JsonPropertyName("var_provincia_residenza")] public string? ProvinciaResidenza { get; set; }
    [JsonPropertyName("var_regione_residenza")] public string? RegioneResidenza { get; set; }
    [JsonPropertyName("var_cap_residenza")] public string? CapResidenza { get; set; }
    [JsonPropertyName("var_nazione_residenza")] public string? NazioneResidenza { get; set; }

    [JsonPropertyName("var_indirizzo_domicilio")] public string? IndirizzoDomicilio { get; set; }
    [JsonPropertyName("var_civico_domicilio")] public string? CivicoDomicilio { get; set; }
    [JsonPropertyName("var_comune_domicilio")] public string? ComuneDomicilio { get; set; }
    [JsonPropertyName("var_provincia_domicilio")] public string? ProvinciaDomicilio { get; set; }
    [JsonPropertyName("var_regione_domicilio")] public string? RegioneDomicilio { get; set; }
    [JsonPropertyName("var_cap_domicilio")] public string? CapDomicilio { get; set; }
    [JsonPropertyName("var_nazione_domicilio")] public string? NazioneDomicilio { get; set; }

    [JsonPropertyName("var_email")] public string? Email { get; set; }
    [JsonPropertyName("var_pec")] public string? Pec { get; set; }
    [JsonPropertyName("var_telefono_fisso")] public string? TelefonoFisso { get; set; }
    [JsonPropertyName("var_numero_cellulare")] public string? Cellulare { get; set; }

    [JsonPropertyName("var_ammontaredelcreditodiimposta")] public decimal? AmmontareCreditoImposta { get; set; }
    [JsonPropertyName("var_baseimponibile")] public decimal? BaseImponibile { get; set; }
    [JsonPropertyName("var_prezzovalore")] public int? PrezzoValore { get; set; }
    [JsonPropertyName("var_richiestadiagevolazionifiscali")] public int? RichiestaAgevolazioniFiscali { get; set; }
    [JsonPropertyName("var_venditasoggettaaiva")] public int? VenditaSoggettaIva { get; set; }
}

public static partial class PreistruttoriaContract
{
    // shortcut: del filtro OData e' supportato solo "_var_casoid_value eq <guid>" (l'unico usato dal sito).
    [GeneratedRegex(@"^\s*_var_casoid_value\s+eq\s+([0-9a-fA-F\-]{36})\s*$", RegexOptions.IgnoreCase)] private static partial Regex FiltroCaso();

    static T? En<T>(int? v, T? corrente) where T : struct, Enum => v is { } x && Enum.IsDefined(typeof(T), x) ? (T)(object)x : corrente;

    public static PreistruttoriaDto ToDto(Preistruttoria p) => new()
    {
        Id = p.Id, CasoIdValue = p.IncidentId, Completata = p.Completata, Note = p.Note, StateCode = 0, StatusCode = 1,
        NProvvedimentoDelGiudice = p.NProvvedimentoDelGiudice, DataProvvedimentoDelGiudice = p.DataProvvedimentoDelGiudice,
        NPermessoDiSoggiorno = p.NPermessoDiSoggiorno, PagamentoMarcaDaBollo = p.PagamentoMarcaDaBollo, VersamentoDellaCauzione = p.VersamentoDellaCauzione,
        NDocumentoIdentitaConiuge = p.NDocumentoIdentitaConiuge, NCodiceFiscaleConiuge = p.NCodiceFiscaleConiuge,
        NDocumentoIdentitaFirmatario = p.NDocumentoIdentitaFirmatario, NCodiceFiscaleFirmatario = p.NCodiceFiscaleFirmatario,
        NDocumentoIdentitaOfferente = p.NDocumentoIdentitaOfferente, NCodiceFiscaleOfferente = p.NCodiceFiscaleOfferente,
        NDocumentoPoteriOfferente = p.NDocumentoPoteriOfferente, TipologiaDocumentoPoteriOfferente = p.TipologiaDocumentoPoteriOfferente,
        NRepertorioProcuraSpeciale = p.NRepertorioProcuraSpeciale, DataRilascioProcuraSpeciale = p.DataRilascioProcuraSpeciale,
        NomeNotaioProcuraSpeciale = p.NomeNotaioProcuraSpeciale, NProcuraSpecialeNotarileAlSottoscrittore = p.NProcuraSpecialeNotarileAlSottoscrittore,
        NRegistrazioneProcuraSpeciale = p.NRegistrazioneProcuraSpeciale,
        NRepertorioAti = p.NRepertorioAti, DataRilascioAti = p.DataRilascioAti, NomeNotaioAti = p.NomeNotaioAti, NRegistrazioneAti = p.NRegistrazioneAti,
        Pec = p.Pec, FirmaDigitale = p.FirmaDigitale, SpidCie = p.SpidCie, RichiestaAgevolazioniFiscali = p.RichiestaAgevolazioniFiscali,
        AmmontareCreditoImposta = p.AmmontareCreditoImposta, PercentualeAcquistoOfferente = p.PercentualeAcquistoOfferente,
        PrezzoAggiudicazione = p.PrezzoAggiudicazione, VenditaSoggettaIva = p.VenditaSoggettaIva, AgevolazioniPrimaCasa = p.AgevolazioniPrimaCasa,
        PrezzoValore = p.PrezzoValore, BaseImponibile = p.BaseImponibile, DataBonifico = p.DataBonifico,
        IbanBeneficiario = p.IbanBeneficiario, IbanRestituzioneCauzione = p.IbanRestituzioneCauzione, IbanVersamentoCauzione = p.IbanVersamentoCauzione,
        ImportoCauzione = p.ImportoCauzione, NumeroCro = p.NumeroCro, PrezzoOfferto = p.PrezzoOfferto, RiferimentiVersamento = p.RiferimentiVersamento,
        TerminePagamentoSaldo = p.TerminePagamentoSaldo, TipoCartaCredito = p.TipoCartaCredito, TipoDepositoCauzione = p.TipoDepositoCauzione,
    };

    /// <summary>Applica solo i campi valorizzati (semantica PATCH).</summary>
    public static void Applica(Preistruttoria p, PreistruttoriaDto d)
    {
        p.Completata = d.Completata ?? p.Completata; p.Note = d.Note ?? p.Note;
        p.NProvvedimentoDelGiudice = d.NProvvedimentoDelGiudice ?? p.NProvvedimentoDelGiudice;
        p.DataProvvedimentoDelGiudice = d.DataProvvedimentoDelGiudice ?? p.DataProvvedimentoDelGiudice;
        p.NPermessoDiSoggiorno = d.NPermessoDiSoggiorno ?? p.NPermessoDiSoggiorno;
        p.PagamentoMarcaDaBollo = d.PagamentoMarcaDaBollo ?? p.PagamentoMarcaDaBollo;
        p.VersamentoDellaCauzione = d.VersamentoDellaCauzione ?? p.VersamentoDellaCauzione;
        p.NDocumentoIdentitaConiuge = d.NDocumentoIdentitaConiuge ?? p.NDocumentoIdentitaConiuge;
        p.NCodiceFiscaleConiuge = d.NCodiceFiscaleConiuge ?? p.NCodiceFiscaleConiuge;
        p.NDocumentoIdentitaFirmatario = d.NDocumentoIdentitaFirmatario ?? p.NDocumentoIdentitaFirmatario;
        p.NCodiceFiscaleFirmatario = d.NCodiceFiscaleFirmatario ?? p.NCodiceFiscaleFirmatario;
        p.NDocumentoIdentitaOfferente = d.NDocumentoIdentitaOfferente ?? p.NDocumentoIdentitaOfferente;
        p.NCodiceFiscaleOfferente = d.NCodiceFiscaleOfferente ?? p.NCodiceFiscaleOfferente;
        p.NDocumentoPoteriOfferente = d.NDocumentoPoteriOfferente ?? p.NDocumentoPoteriOfferente;
        p.TipologiaDocumentoPoteriOfferente = d.TipologiaDocumentoPoteriOfferente ?? p.TipologiaDocumentoPoteriOfferente;
        p.NRepertorioProcuraSpeciale = d.NRepertorioProcuraSpeciale ?? p.NRepertorioProcuraSpeciale;
        p.DataRilascioProcuraSpeciale = d.DataRilascioProcuraSpeciale ?? p.DataRilascioProcuraSpeciale;
        p.NomeNotaioProcuraSpeciale = d.NomeNotaioProcuraSpeciale ?? p.NomeNotaioProcuraSpeciale;
        p.NProcuraSpecialeNotarileAlSottoscrittore = d.NProcuraSpecialeNotarileAlSottoscrittore ?? p.NProcuraSpecialeNotarileAlSottoscrittore;
        p.NRegistrazioneProcuraSpeciale = d.NRegistrazioneProcuraSpeciale ?? p.NRegistrazioneProcuraSpeciale;
        p.NRepertorioAti = d.NRepertorioAti ?? p.NRepertorioAti; p.DataRilascioAti = d.DataRilascioAti ?? p.DataRilascioAti;
        p.NomeNotaioAti = d.NomeNotaioAti ?? p.NomeNotaioAti; p.NRegistrazioneAti = d.NRegistrazioneAti ?? p.NRegistrazioneAti;
        p.Pec = d.Pec ?? p.Pec; p.FirmaDigitale = d.FirmaDigitale ?? p.FirmaDigitale; p.SpidCie = d.SpidCie ?? p.SpidCie;
        p.RichiestaAgevolazioniFiscali = d.RichiestaAgevolazioniFiscali ?? p.RichiestaAgevolazioniFiscali;
        p.AmmontareCreditoImposta = d.AmmontareCreditoImposta ?? p.AmmontareCreditoImposta;
        p.PercentualeAcquistoOfferente = d.PercentualeAcquistoOfferente ?? p.PercentualeAcquistoOfferente;
        p.PrezzoAggiudicazione = d.PrezzoAggiudicazione ?? p.PrezzoAggiudicazione;
        p.VenditaSoggettaIva = d.VenditaSoggettaIva ?? p.VenditaSoggettaIva;
        p.AgevolazioniPrimaCasa = d.AgevolazioniPrimaCasa ?? p.AgevolazioniPrimaCasa;
        p.PrezzoValore = d.PrezzoValore ?? p.PrezzoValore; p.BaseImponibile = d.BaseImponibile ?? p.BaseImponibile;
        p.DataBonifico = d.DataBonifico ?? p.DataBonifico;
        p.IbanBeneficiario = d.IbanBeneficiario ?? p.IbanBeneficiario;
        p.IbanRestituzioneCauzione = d.IbanRestituzioneCauzione ?? p.IbanRestituzioneCauzione;
        p.IbanVersamentoCauzione = d.IbanVersamentoCauzione ?? p.IbanVersamentoCauzione;
        p.ImportoCauzione = d.ImportoCauzione ?? p.ImportoCauzione; p.NumeroCro = d.NumeroCro ?? p.NumeroCro;
        p.PrezzoOfferto = d.PrezzoOfferto ?? p.PrezzoOfferto;
        p.RiferimentiVersamento = d.RiferimentiVersamento ?? p.RiferimentiVersamento;
        p.TerminePagamentoSaldo = d.TerminePagamentoSaldo ?? p.TerminePagamentoSaldo;
        p.TipoCartaCredito = d.TipoCartaCredito ?? p.TipoCartaCredito;
        p.TipoDepositoCauzione = d.TipoDepositoCauzione ?? p.TipoDepositoCauzione;
    }

    public static OfferenteDto ToDto(Offerente o) => new()
    {
        Id = o.Id, CasoIdValue = o.IncidentId, Codice = o.Codice, Tipo = (int?)o.Tipo, Titolo = (int?)o.Titolo, Diritto = (int?)o.Diritto, Quota = o.Quota,
        Nome = o.Nome, Cognome = o.Cognome, DataNascita = o.DataNascita, CittaNascita = o.CittaNascita, ProvinciaNascita = o.ProvinciaNascita,
        RegioneNascita = o.RegioneNascita, NazioneNascita = o.NazioneNascita, CodiceFiscale = o.CodiceFiscale, PaeseCittadinanza = o.PaeseCittadinanza,
        RagioneSociale = o.RagioneSociale, PartitaIva = o.PartitaIva,
        IndirizzoResidenza = o.IndirizzoResidenza, CivicoResidenza = o.CivicoResidenza, ComuneResidenza = o.ComuneResidenza,
        ProvinciaResidenza = o.ProvinciaResidenza, RegioneResidenza = o.RegioneResidenza, CapResidenza = o.CapResidenza, NazioneResidenza = o.NazioneResidenza,
        IndirizzoDomicilio = o.IndirizzoDomicilio, CivicoDomicilio = o.CivicoDomicilio, ComuneDomicilio = o.ComuneDomicilio,
        ProvinciaDomicilio = o.ProvinciaDomicilio, RegioneDomicilio = o.RegioneDomicilio, CapDomicilio = o.CapDomicilio, NazioneDomicilio = o.NazioneDomicilio,
        Email = o.Email, Pec = o.Pec, TelefonoFisso = o.TelefonoFisso, Cellulare = o.Cellulare,
        AmmontareCreditoImposta = o.AmmontareCreditoImposta, BaseImponibile = o.BaseImponibile, PrezzoValore = o.PrezzoValore,
        RichiestaAgevolazioniFiscali = o.RichiestaAgevolazioniFiscali, VenditaSoggettaIva = o.VenditaSoggettaIva,
    };

    public static void Applica(Offerente o, OfferenteDto d)
    {
        o.Codice = d.Codice ?? o.Codice; o.Tipo = En(d.Tipo, o.Tipo); o.Titolo = En(d.Titolo, o.Titolo); o.Diritto = En(d.Diritto, o.Diritto);
        o.Quota = d.Quota ?? o.Quota;
        o.Nome = d.Nome ?? o.Nome; o.Cognome = d.Cognome ?? o.Cognome; o.DataNascita = d.DataNascita ?? o.DataNascita;
        o.CittaNascita = d.CittaNascita ?? o.CittaNascita; o.ProvinciaNascita = d.ProvinciaNascita ?? o.ProvinciaNascita;
        o.RegioneNascita = d.RegioneNascita ?? o.RegioneNascita; o.NazioneNascita = d.NazioneNascita ?? o.NazioneNascita;
        o.CodiceFiscale = d.CodiceFiscale ?? o.CodiceFiscale; o.PaeseCittadinanza = d.PaeseCittadinanza ?? o.PaeseCittadinanza;
        o.RagioneSociale = d.RagioneSociale ?? o.RagioneSociale; o.PartitaIva = d.PartitaIva ?? o.PartitaIva;
        o.IndirizzoResidenza = d.IndirizzoResidenza ?? o.IndirizzoResidenza; o.CivicoResidenza = d.CivicoResidenza ?? o.CivicoResidenza;
        o.ComuneResidenza = d.ComuneResidenza ?? o.ComuneResidenza; o.ProvinciaResidenza = d.ProvinciaResidenza ?? o.ProvinciaResidenza;
        o.RegioneResidenza = d.RegioneResidenza ?? o.RegioneResidenza; o.CapResidenza = d.CapResidenza ?? o.CapResidenza;
        o.NazioneResidenza = d.NazioneResidenza ?? o.NazioneResidenza;
        o.IndirizzoDomicilio = d.IndirizzoDomicilio ?? o.IndirizzoDomicilio; o.CivicoDomicilio = d.CivicoDomicilio ?? o.CivicoDomicilio;
        o.ComuneDomicilio = d.ComuneDomicilio ?? o.ComuneDomicilio; o.ProvinciaDomicilio = d.ProvinciaDomicilio ?? o.ProvinciaDomicilio;
        o.RegioneDomicilio = d.RegioneDomicilio ?? o.RegioneDomicilio; o.CapDomicilio = d.CapDomicilio ?? o.CapDomicilio;
        o.NazioneDomicilio = d.NazioneDomicilio ?? o.NazioneDomicilio;
        o.Email = d.Email ?? o.Email; o.Pec = d.Pec ?? o.Pec; o.TelefonoFisso = d.TelefonoFisso ?? o.TelefonoFisso; o.Cellulare = d.Cellulare ?? o.Cellulare;
        o.AmmontareCreditoImposta = d.AmmontareCreditoImposta ?? o.AmmontareCreditoImposta; o.BaseImponibile = d.BaseImponibile ?? o.BaseImponibile;
        o.PrezzoValore = d.PrezzoValore ?? o.PrezzoValore;
        o.RichiestaAgevolazioniFiscali = d.RichiestaAgevolazioniFiscali ?? o.RichiestaAgevolazioniFiscali;
        o.VenditaSoggettaIva = d.VenditaSoggettaIva ?? o.VenditaSoggettaIva;
    }

    public static void MapPreistruttoria(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/preistruttoria").RequireAuthorization()
            .WithMetadata(new ServiceResource("preistruttoria")).AddEndpointFilter<ServiceTokenFilter>();

        g.MapGet("/", async (string? filter, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (filter is null || FiltroCaso().Match(filter) is not { Success: true } m) return Results.BadRequest(new { message = "Filtro non supportato." });
            var caso = Guid.Parse(m.Groups[1].Value);
            return Results.Ok(await db.Preistruttorie.Where(p => p.IncidentId == caso).Select(p => ToDto(p)).ToListAsync(ct));
        });

        g.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await db.Preistruttorie.FindAsync([id], ct) is { } p ? Results.Ok(ToDto(p)) : Results.NotFound());

        g.MapPost("/", async (PreistruttoriaDto d, AssoAsteDbContext db, IncidentStateService stati, CancellationToken ct) =>
        {
            var caso = RichiesteContract.Bind(d.CasoBind);
            if (caso is null || !await db.Incidenti.AnyAsync(i => i.Id == caso, ct))
                return Results.BadRequest(new { message = "Richiesta mancante o inesistente (var_casoid@odata.bind)." });
            if (await db.Preistruttorie.AnyAsync(p => p.IncidentId == caso, ct))
                return Results.Conflict(new { message = "La richiesta ha gia' una preistruttoria." });
            var p = new Preistruttoria { IncidentId = caso.Value };
            Applica(p, d);
            db.Preistruttorie.Add(p);
            await db.SaveChangesAsync(ct);
            await ChiudiSeCompletata(p, stati, ct);
            return Results.Created($"/api/preistruttoria/{p.Id}", ToDto(p));
        });

        Delegate update = async (Guid id, PreistruttoriaDto d, AssoAsteDbContext db, IncidentStateService stati, CancellationToken ct) =>
        {
            if (await db.Preistruttorie.FindAsync([id], ct) is not { } p) return Results.NotFound();
            Applica(p, d);
            await db.SaveChangesAsync(ct);
            await ChiudiSeCompletata(p, stati, ct);
            return Results.Created($"/api/preistruttoria/{p.Id}", ToDto(p));
        };
        g.MapPut("/{id:guid}", update);
        g.MapPatch("/{id:guid}", update);

        var o = app.MapGroup("/api/var_offerente").RequireAuthorization()
            .WithMetadata(new ServiceResource("offerente")).AddEndpointFilter<ServiceTokenFilter>();

        o.MapGet("/", async (string? filter, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (filter is null || FiltroCaso().Match(filter) is not { Success: true } m) return Results.BadRequest(new { message = "Filtro non supportato." });
            var caso = Guid.Parse(m.Groups[1].Value);
            return Results.Ok(await db.Offerenti.Where(x => x.IncidentId == caso).Select(x => ToDto(x)).ToListAsync(ct));
        });

        o.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await db.Offerenti.FindAsync([id], ct) is { } x ? Results.Ok(ToDto(x)) : Results.NotFound());

        o.MapPost("/", async (OfferenteDto d, AssoAsteDbContext db, CancellationToken ct) =>
        {
            var caso = RichiesteContract.Bind(d.CasoBind);
            if (caso is null || !await db.Incidenti.AnyAsync(i => i.Id == caso, ct))
                return Results.BadRequest(new { message = "Richiesta mancante o inesistente (var_casoid@odata.bind)." });
            var x = new Offerente { IncidentId = caso.Value };
            Applica(x, d);
            db.Offerenti.Add(x);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/var_offerente/{x.Id}", ToDto(x));
        });

        Delegate updateOfferente = async (Guid id, OfferenteDto d, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (await db.Offerenti.FindAsync([id], ct) is not { } x) return Results.NotFound();
            Applica(x, d);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/var_offerente/{x.Id}", ToDto(x));
        };
        o.MapPut("/{id:guid}", updateOfferente);
        o.MapPatch("/{id:guid}", updateOfferente);

        o.MapDelete("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (await db.Offerenti.FindAsync([id], ct) is not { } x) return Results.NotFound();
            db.Offerenti.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    // Preistruttoria completata: la richiesta passa a "In lavorazione" solo se e' in acquisizione dati; altrimenti non e' un errore.
    static async Task ChiudiSeCompletata(Preistruttoria p, IncidentStateService stati, CancellationToken ct)
    {
        if (!p.Completata) return;
        try { await stati.Applica(p.IncidentId, "PreistruttoriaCompletata", "sistema", ct: ct); }
        catch (TransizioneNonValidaException) { }
    }
}
