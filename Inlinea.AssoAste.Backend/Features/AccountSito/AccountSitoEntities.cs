namespace Inlinea.AssoAste.Backend.Features.AccountSito;

// Tabelle del vecchio sito (schema dbo, schema verificato sul DB reale, collation Latin1_General_CI_AS), escluse dalle migration.
// Scrivibili solo da AccountSitoService.
public class AnagraficaPwdLegacy
{
    public int IdAnagrafica { get; set; }
    public byte[] Password { get; set; } = []; // varbinary(64): hash legacy
    public DateTime? DataUltimoCambioPassword { get; set; }
}

public class UserPrivacyLegacy
{
    public int Id { get; set; }
    public Guid IdAnagrafica { get; set; } // = Anagrafica.GlobalId, non Anagrafica.Id
    public int IdConsenso { get; set; }
    public bool Attivo { get; set; }
    public DateTime DataInizio { get; set; }
    public DateTime DataFine { get; set; }
}

public class TipoConsensoLegacy
{
    public int Id { get; set; }
    public string Descrizione { get; set; } = "";
    public int IdVersione { get; set; }
    public bool Obbligatorio { get; set; }
    public bool Newsletter { get; set; }
}

/// <summary>Credenziali del sito gestite dal Backend (schema crm). Senza riga vale ancora la password legacy.</summary>
public class CredenzialeSito
{
    public int AnagraficaId { get; set; }
    public required string Hash { get; set; }
    public DateTime? CambioLegacyIl { get; set; }
    public int TentativiFalliti { get; set; }
    public DateTime? BloccatoFino { get; set; }
    public Guid Stamp { get; set; } = Guid.NewGuid();
    public DateTime AggiornatoIl { get; set; } = DateTime.UtcNow;
}

public enum ScopoToken { MagicLink, Attivazione, Reset }

public class TokenAccesso
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int AnagraficaId { get; set; }
    public ScopoToken Scopo { get; set; }
    public required byte[] HashToken { get; set; }
    public DateTime CreatoIl { get; set; } = DateTime.UtcNow;
    public DateTime ScadeIl { get; set; }
    public DateTime? UsatoIl { get; set; }
}
