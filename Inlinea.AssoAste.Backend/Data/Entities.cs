namespace Inlinea.AssoAste.Backend.Data;

// Codici numerici = valori originali dell'option set del CRM, cosi' l'import non richiede mappature.
// shortcut: enum nel codice per i valori del CRM (non tabelle di lookup), da trasformare in tabelle se lo staff deve modificarli.
public enum StatoContratto { Generato = 806350000, Inviato = 806350001, Firmato = 806350002, Rifiutato = 806350003 }
public enum StatoNotifica { InvioInCorso = 806350000, Inviata = 806350001, Errore = 806350002 }
public enum TipoFirmaNamirial { TriennaleVideoCall = 806350000, TriennaleSpidCie = 806350001, DisposableSpidCie = 806350002 }
// Pagamento: modello del nuovo sistema (spec 2026-11-18-contratto-pagamenti, par. 5); i valori CRM si convertono in PagamentoCrm.
public enum MetodoPagamento { Carta = 0, Bonifico = 1, CartaLink = 2 }
public enum StatoPagamento { DaPagare = 0, ContabileDaVerificare = 1, Pagato = 2, ContabileRespinta = 3 }
public enum TipoOffertente { PersonaFisica = 806350000, PersonaGiuridica = 806350001, AltriEntiCollettivi = 806350002 }
public enum TitoloOfferente { Personale = 806350000, RappresentanteLegale = 806350001, PersonaDaNominare = 806350002, Procuratore = 806350003, TutoreLegale = 806350004, Altro = 806350005 }
public enum DirittoOfferente { Proprieta = 806350000, NudaProprieta = 806350001, UsufruttoSuperiore = 806350002, Usufrutto = 806350003, Superficie = 806350004 }
public enum TipoAttivita { Email, Nota, Telefonata, CambioStato, Sistema }
public enum DirezioneAttivita { Entrata, Uscita }
public enum OrigineAttivita { Manuale, ImportCrm, Casella, Sistema }

public class Contatto
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    public string? Nome { get; set; }
    public string? Cognome { get; set; }
    public string? RagioneSociale { get; set; }
    public string? PartitaIva { get; set; }
    public string? CodiceFiscale { get; set; }
    public string? CodiceSdi { get; set; }
    public string? Email { get; set; }
    public string? Pec { get; set; }
    public string? Cellulare { get; set; }
    public string? Telefono { get; set; }
    public string? Indirizzo { get; set; }
    public string? Comune { get; set; }
    public string? Cap { get; set; }
    public string? Provincia { get; set; }
    public int? TipoCliente { get; set; }
    /// <summary>Link a Anagrafica (GlobalId) del DB attuale.</summary>
    public Guid? AnagraficaGlobalId { get; set; }
    public bool Attivo { get; set; } = true;
}

public class Prodotto
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    public required string Nome { get; set; }
    public int? TipoPacchetto { get; set; }
    public decimal Prezzo { get; set; }
    public decimal AliquotaIva { get; set; } = 22m;
    public bool Attivo { get; set; } = true;
    /// <summary>Acquistarlo aggiunge alla richiesta il prodotto Bollo Digitale.</summary>
    public bool RichiedeBollo { get; set; }
    /// <summary>È il prodotto Bollo Digitale (al massimo uno attivo).</summary>
    public bool BolloDigitale { get; set; }
}

/// <summary>Indirizzo interno (staff) che riceve le notifiche dei pacchetti a cui è collegato.</summary>
public class DestinatarioStaff
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Nome { get; set; }
    public required string Email { get; set; }
    public bool Attivo { get; set; } = true;
}

public class ProdottoDestinatarioStaff
{
    public Guid ProdottoId { get; set; }
    public Guid DestinatarioStaffId { get; set; }
}

/// <summary>Dati di fatturazione inseriti all'acquisto: copia sulla richiesta, il contatto esistente non viene sovrascritto.</summary>
public class DatiFatturazione
{
    public string? Nome { get; set; }
    public string? Cognome { get; set; }
    public string? RagioneSociale { get; set; }
    public string? PartitaIva { get; set; }
    public string? CodiceFiscale { get; set; }
    public string? CodiceSdi { get; set; }
    public string? Pec { get; set; }
    public string? Indirizzo { get; set; }
    public string? Comune { get; set; }
    public string? Cap { get; set; }
    public string? Provincia { get; set; }
}

/// <summary>
/// Componente di un bundle (CRM: productassociation). Un prodotto è un bundle se ha componenti; il prezzo del bundle
/// è il suo Prezzo (non la somma dei componenti). Un livello solo: un bundle non può essere componente di un altro.
/// </summary>
public class ProdottoComponente
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    public Guid BundleId { get; set; }
    public Guid ComponenteId { get; set; }
    public int Quantita { get; set; } = 1;
}

public class StatoIncident
{
    public int Id { get; set; }
    public required string Codice { get; set; }
    public required string Nome { get; set; }
    public bool Finale { get; set; }
}

public class TransizioneStato
{
    public int Id { get; set; }
    public int DaStatoId { get; set; }
    public int AStatoId { get; set; }
    public required string Evento { get; set; }
    /// <summary>true = scatta dalla procedura; false = solo staff.</summary>
    public bool Automatica { get; set; }
}

public class Incident
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    /// <summary>Sequence DB: sostituisce ticketnumber del CRM.</summary>
    public long Numero { get; set; }
    /// <summary>ticketnumber originale del CRM (migrati): il sito lo usa per le cartelle degli allegati, quindi va conservato.</summary>
    public string? TicketNumberCrm { get; set; }
    public Guid ContattoId { get; set; }
    public Contatto? Contatto { get; set; }
    public string? Titolo { get; set; }
    public string? Descrizione { get; set; }
    public Guid? TribunaleId { get; set; }
    public Guid? TipoProceduraId { get; set; }
    public string? NumeroProcedura { get; set; }
    public string? AnnoProcedura { get; set; }
    public string? Lotto { get; set; }
    public string? IdAsta { get; set; }
    public string? Ruolo { get; set; }
    public int? TipoPacchetto { get; set; }
    public int? TipologiaOfferente { get; set; }
    public DateTime? TerminePresentazioneOfferte { get; set; }

    public int StatoId { get; set; }
    public StatoIncident? Stato { get; set; }

    // Contratto e pagamento (spec 2026-11-18-contratto-pagamenti, par. 5): il pagamento segue la firma.
    public StatoContratto? Contratto { get; set; }
    /// <summary>Scelta del cliente al checkout: solo una preferenza.</summary>
    public MetodoPagamento? PreferenzaPagamento { get; set; }
    /// <summary>Metodo deciso dallo staff all'invio del contratto.</summary>
    public MetodoPagamento? MetodoPagamento { get; set; }
    public StatoPagamento StatoPagamento { get; set; } = StatoPagamento.DaPagare;
    public DatiFatturazione? Fatturazione { get; set; }
    public string? DocuSignEnvelopeId { get; set; }
    /// <summary>Codice opaco del link di pagamento Stripe (CartaLink), usato nell'URL pubblico.</summary>
    public string? CodicePagamento { get; set; }
    public string? StripeSessionId { get; set; }
    public StatoNotifica? NotificaPostFirma { get; set; }
    public StatoNotifica? NotificaConsulente { get; set; }
    /// <summary>Canale con cui è partita la mail di firma della busta corrente (null = busta precedente all'impostazione: DocuSign).</summary>
    public CanaleEmailFirma? CanaleEmailFirma { get; set; }
    public TipoFirmaNamirial? FirmaNamirial { get; set; }
    public StatoNotifica? StatoFirmaNamirial { get; set; }

    public DateTime CreatoIl { get; set; } = DateTime.UtcNow;
    public DateTime? AggiornatoIl { get; set; }

    /// <summary>Staff che segue la pratica, alla pari. Lo modifica solo AssegnazioneService.</summary>
    public List<IncidentAssegnatario> Assegnatari { get; set; } = [];

    public List<IncidentRiga> Righe { get; set; } = [];
    /// <summary>Sconto sull'intera richiesta, in euro IVA esclusa, deciso dallo staff: si toglie dall'imponibile delle righe.</summary>
    public decimal Sconto { get; set; }
    public Preistruttoria? Preistruttoria { get; set; }
    public List<Offerente> Offerenti { get; set; } = [];
    public List<Attivita> Attivita { get; set; } = [];
}

/// <summary>Una persona dello staff che segue la pratica (account di dominio; confronto senza maiuscole/minuscole).</summary>
public class IncidentAssegnatario
{
    public Guid IncidentId { get; set; }
    public required string Account { get; set; }
    public DateTime AssegnatoIl { get; set; } = DateTime.UtcNow;
}

/// <summary>Riga d'acquisto: nome, prezzo e IVA sono una copia fatta al momento dell'acquisto.</summary>
public class IncidentRiga
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    public Guid IncidentId { get; set; }
    public Guid? ProdottoId { get; set; }
    public required string Nome { get; set; }
    public decimal Prezzo { get; set; }
    public decimal AliquotaIva { get; set; }
    /// <summary>Sconto della riga in percentuale (0-100) su prezzo × quantità.</summary>
    public decimal Sconto { get; set; }
    public int Quantita { get; set; } = 1;
}

public class Preistruttoria
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    public Guid IncidentId { get; set; }
    public bool Completata { get; set; }
    public string? Note { get; set; }

    public string? NProvvedimentoDelGiudice { get; set; }
    public string? DataProvvedimentoDelGiudice { get; set; }
    public string? NPermessoDiSoggiorno { get; set; }
    public bool PagamentoMarcaDaBollo { get; set; }
    public bool VersamentoDellaCauzione { get; set; }

    public string? NDocumentoIdentitaConiuge { get; set; }
    public string? NCodiceFiscaleConiuge { get; set; }
    public string? NDocumentoIdentitaFirmatario { get; set; }
    public string? NCodiceFiscaleFirmatario { get; set; }
    public string? NDocumentoIdentitaOfferente { get; set; }
    public string? NCodiceFiscaleOfferente { get; set; }
    public string? NDocumentoPoteriOfferente { get; set; }
    public string? TipologiaDocumentoPoteriOfferente { get; set; }

    public string? NRepertorioProcuraSpeciale { get; set; }
    public string? DataRilascioProcuraSpeciale { get; set; }
    public string? NomeNotaioProcuraSpeciale { get; set; }
    public string? NProcuraSpecialeNotarileAlSottoscrittore { get; set; }
    public string? NRegistrazioneProcuraSpeciale { get; set; }

    public string? NRepertorioAti { get; set; }
    public string? DataRilascioAti { get; set; }
    public string? NomeNotaioAti { get; set; }
    public string? NRegistrazioneAti { get; set; }

    public int? Pec { get; set; }
    public int? FirmaDigitale { get; set; }
    public int? SpidCie { get; set; }
    public int? RichiestaAgevolazioniFiscali { get; set; }

    public decimal? AmmontareCreditoImposta { get; set; }
    public decimal? PercentualeAcquistoOfferente { get; set; }
    public decimal? PrezzoAggiudicazione { get; set; }
    public int? VenditaSoggettaIva { get; set; }
    public int? AgevolazioniPrimaCasa { get; set; }
    public int? PrezzoValore { get; set; }
    public decimal? BaseImponibile { get; set; }

    public DateTime? DataBonifico { get; set; }
    public string? IbanBeneficiario { get; set; }
    public string? IbanRestituzioneCauzione { get; set; }
    public string? IbanVersamentoCauzione { get; set; }
    public decimal? ImportoCauzione { get; set; }
    public string? NumeroCro { get; set; }
    public decimal? PrezzoOfferto { get; set; }
    public string? RiferimentiVersamento { get; set; }
    public DateTime? TerminePagamentoSaldo { get; set; }
    public int? TipoCartaCredito { get; set; }
    public int? TipoDepositoCauzione { get; set; }
}

public class Offerente
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    public Guid IncidentId { get; set; }
    public string? Codice { get; set; }
    public TipoOffertente? Tipo { get; set; }
    public TitoloOfferente? Titolo { get; set; }
    public DirittoOfferente? Diritto { get; set; }
    public int? Quota { get; set; }

    public string? Nome { get; set; }
    public string? Cognome { get; set; }
    public string? DataNascita { get; set; }
    public string? CittaNascita { get; set; }
    public string? ProvinciaNascita { get; set; }
    public string? RegioneNascita { get; set; }
    public string? NazioneNascita { get; set; }
    public string? CodiceFiscale { get; set; }
    public string? PaeseCittadinanza { get; set; }
    public string? RagioneSociale { get; set; }
    public string? PartitaIva { get; set; }

    public string? IndirizzoResidenza { get; set; }
    public string? CivicoResidenza { get; set; }
    public string? ComuneResidenza { get; set; }
    public string? ProvinciaResidenza { get; set; }
    public string? RegioneResidenza { get; set; }
    public string? CapResidenza { get; set; }
    public string? NazioneResidenza { get; set; }

    public string? IndirizzoDomicilio { get; set; }
    public string? CivicoDomicilio { get; set; }
    public string? ComuneDomicilio { get; set; }
    public string? ProvinciaDomicilio { get; set; }
    public string? RegioneDomicilio { get; set; }
    public string? CapDomicilio { get; set; }
    public string? NazioneDomicilio { get; set; }

    public string? Email { get; set; }
    public string? Pec { get; set; }
    public string? TelefonoFisso { get; set; }
    public string? Cellulare { get; set; }

    public decimal? AmmontareCreditoImposta { get; set; }
    public decimal? BaseImponibile { get; set; }
    public int? PrezzoValore { get; set; }
    public int? RichiestaAgevolazioniFiscali { get; set; }
    public int? VenditaSoggettaIva { get; set; }
}

/// <summary>Timeline della richiesta. Append-only: non si modifica e non si cancella.</summary>
public class Attivita
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LegacyCrmId { get; set; }
    public Guid IncidentId { get; set; }
    public TipoAttivita Tipo { get; set; }
    public DirezioneAttivita? Direzione { get; set; }
    public string? Autore { get; set; }
    public DateTime Data { get; set; } = DateTime.UtcNow;
    public string? Oggetto { get; set; }
    public string? Corpo { get; set; }
    public OrigineAttivita Origine { get; set; } = OrigineAttivita.Manuale;
    public string? MessageId { get; set; }
    public string? ThreadId { get; set; }
    public List<AttivitaAllegato> Allegati { get; set; } = [];
}

/// <summary>Testo corrente di un modello email; codici, campi e testo originale stanno nel catalogo (Features/Email).</summary>
public class ModelloEmail
{
    public required string Codice { get; set; }
    public required string MittenteIndirizzo { get; set; }
    public string? MittenteNome { get; set; }
    public string? RispondiA { get; set; }
    public required string A { get; set; }
    public string? Cc { get; set; }
    public string? Ccn { get; set; }
    public bool CcnGenerale { get; set; }
    public bool UnaPerDestinatario { get; set; }
    public required string Oggetto { get; set; }
    public required string Corpo { get; set; }
    public bool Attivo { get; set; } = true;
    public string? ModificatoDa { get; set; }
    public DateTime? ModificatoIl { get; set; }
    public List<ModelloEmailAllegato> Allegati { get; set; } = [];
}

/// <summary>Testo HTML modificato di un documento generato (es. "contratto"). Nessuna riga = testo originale del codice.</summary>
public class ModelloDocumento
{
    public required string Codice { get; set; }
    public required string Corpo { get; set; }
    public string? ModificatoDa { get; set; }
    public DateTime? ModificatoIl { get; set; }
}

/// <summary>Chi invia la mail con il link di firma del contratto.</summary>
public enum CanaleEmailFirma { DocuSign = 0, AssoAste = 1 }

/// <summary>Impostazione modificabile dal pannello (chiave/valore testuale).</summary>
public class Impostazione
{
    public required string Chiave { get; set; }
    public required string Valore { get; set; }
    public string? ModificatoDa { get; set; }
    public DateTime? ModificatoIl { get; set; }
}

public class ModelloEmailAllegato
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ModelloCodice { get; set; }
    public required string NomeFile { get; set; }
    public string? Mime { get; set; }
    public long Dimensione { get; set; }
    /// <summary>Relativo alla radice dello storage: modelli-email\{codice}\{id}_{nome}.</summary>
    public required string Percorso { get; set; }
    public DateTime CaricatoIl { get; set; } = DateTime.UtcNow;
    public string? CaricatoDa { get; set; }
}

public class AttivitaAllegato
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AttivitaId { get; set; }
    public required string NomeFile { get; set; }
    public string? Mime { get; set; }
    /// <summary>Relativo alla radice dello storage (IAllegatoStorage).</summary>
    public required string Percorso { get; set; }
    public long Dimensione { get; set; }
}
