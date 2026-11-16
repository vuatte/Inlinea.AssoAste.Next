namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate;

// Tabelle del vecchio sito (schema dbo), SOLA LETTURA: usare solo con AsNoTracking, mai Add/Update/Remove/SaveChanges.
// Escluse dalle migration (ExcludeFromMigrations): le possiede ancora il vecchio sito.
//
// Colonne: NON VERIFICATO sul DB di sviluppo (SQL Server locale non raggiungibile il 2026-11-12);
// nomi e tipi ricavati da Inlinea.AssoAste.BL (Anagrafica, RicercaSalvata), dai mapper e dalle query di
// Inlinea.AssoAste.DAL. Da riverificare con INFORMATION_SCHEMA.COLUMNS prima del primo uso reale.
//
// Mappate SOLO le colonne che un endpoint restituisce o filtra (le altre, es. IdTipoUtente, ContactId,
// DataUltimoAggiornamento, dataUltimaNotificaMail, non servono). Tutte nullable salvo la PK: il vecchio mapper
// tollerava i NULL (GetValueOrDefault) e un solo NULL farebbe fallire l'intera pagina.
//
// dbo.Anagrafica (PK Id, NON VERIFICATO): Id int, Nome string, Cognome string, CodiceFiscale string(16), Email string(100),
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
