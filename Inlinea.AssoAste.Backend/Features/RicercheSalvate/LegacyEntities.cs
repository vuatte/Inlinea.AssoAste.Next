namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate;

// Tabelle del vecchio sito (schema dbo), escluse dalle migration (ExcludeFromMigrations): le possiede ancora il vecchio sito.
// AnagraficaLegacy e' SCRIVIBILE dal Backend solo tramite AccountSitoService (account del sito); gli altri usi
// (Clienti, RicercheSalvate) restano di sola lettura con AsNoTracking. RicercaSalvataLegacy resta SOLA LETTURA.
//
// Schema di dbo.Anagrafica verificato sul DB reale (collation Latin1_General_CI_AS, varchar non Unicode).
// RicercaSalvataLegacy: colonne NON VERIFICATE (da BL/DAL), mappate solo quelle che un endpoint restituisce o filtra.
// Le proprieta' restano nullable (il vecchio mapper tollerava i NULL); il mapping non impone IsRequired (i test InMemory e le letture tollerano righe parziali).
//
// dbo.Anagrafica (PK Id): Id int, Nome string, Cognome string, CodiceFiscale string(16), Email string(100),
//   Username string(50), Attivo bit (unico flag di stato: non c'e' flag di cancellazione), GlobalId uniqueidentifier null,
//   DataCreazione datetime.
// dbo.AnagraficaRicercaSalvata (NON VERIFICATO): la PK si chiama idRicerca (non idRicercaSalvata: vedi
//   RicercaSalvataMapper e SetDataUltimaVisualizzazione), idAnagrafica int, descrizione, dataInserimento datetime,
//   dataUltimaVisualizzazione datetime, jsonParameters (JSON di BL/PreferenzeParameters), notificheMail bit.

public class AnagraficaLegacy
{
    public int Id { get; set; }
    public string? Nome { get; set; }
    public string? Cognome { get; set; }
    public string? CodiceFiscale { get; set; }
    public string? Email { get; set; }
    public string? Username { get; set; }
    public bool? Attivo { get; set; }
    public Guid? GlobalId { get; set; }
    public DateTime? DataCreazione { get; set; }
    public Guid? ContactId { get; set; }
    public byte? IdTipoUtente { get; set; }
    public DateTime? DataUltimoAggiornamento { get; set; }
}

public class RicercaSalvataLegacy
{
    public int IdRicercaSalvata { get; set; } // colonna idRicerca
    public int IdAnagrafica { get; set; }
    public string? Descrizione { get; set; }
    public DateTime? DataInserimento { get; set; }
    public DateTime? DataUltimaVisualizzazione { get; set; } // puo' essere NULL: usare COALESCE con DataInserimento
    public string? JsonParameters { get; set; }
    public bool? NotificheMail { get; set; }
}

// dbo.Tribunali (NON VERIFICATO, da DAL/TribunaleRepository del vecchio sito): ID int PK, Nome, TribunaleID = id CRM var_court
// (lo stesso Guid di Incident.TribunaleId). SOLA LETTURA: serve solo il nome.
public class TribunaleLegacy
{
    public int Id { get; set; }
    public string? Nome { get; set; }
    public Guid? TribunaleId { get; set; }
}
