namespace Inlinea.AssoAste.Backend.Features.Email;

/// <summary>Sezione "Email". Credenziali e indirizzi personali solo da user-secrets / config del server, mai nel repo.</summary>
public class EmailOptions
{
    public SmtpOptions Smtp { get; set; } = new();
    public TestOptions Test { get; set; } = new();
    /// <summary>Copia nascosta generale (indirizzi separati da ;) per i modelli con CcnGenerale.</summary>
    public string? CcnGenerale { get; set; }
}

public class SmtpOptions
{
    /// <summary>Sviluppo: scrive i file .eml in questa cartella invece di inviare (come il legacy). Se impostata, vince su Host.</summary>
    public string? CartellaPickup { get; set; }
    public string? Host { get; set; }
    public int Porta { get; set; } = 25;
    public string? Utente { get; set; }
    public string? Password { get; set; }
    /// <summary>Auto | Nessuna | StartTls | SslOnConnect</summary>
    public string Sicurezza { get; set; } = "Auto";
}

public class TestOptions
{
    /// <summary>Dirottamento verso gli indirizzi di test. Se non indicato: attivo fuori da Production.</summary>
    public bool? Attivo { get; set; }
    public string? A { get; set; }
    public bool IncludiReali { get; set; }
}
