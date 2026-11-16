namespace Inlinea.AssoAste.Backend.Features.Accessi;

public class Ruolo
{
    // Id fissi: referenziati dal seed e dal codice.
    public static readonly Guid AdminId = new("a0000000-0000-0000-0000-000000000001");
    public static readonly Guid UserId = new("a0000000-0000-0000-0000-000000000002");

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Nome { get; set; } = "";
    public string? Descrizione { get; set; }
    /// <summary>I ruoli di sistema (Admin, User) non si eliminano.</summary>
    public bool Sistema { get; set; }
    public ICollection<RuoloPermesso> Permessi { get; set; } = [];
}

public class RuoloPermesso
{
    public Guid RuoloId { get; set; }
    public string Permesso { get; set; } = "";
}

public class UtenteApp
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Account { get; set; } = "";
    public string? NomeVisualizzato { get; set; }
    public bool Attivo { get; set; } = true;
    public DateTime? UltimoAccesso { get; set; }
    public ICollection<UtenteRuolo> Ruoli { get; set; } = [];
}

public class UtenteRuolo
{
    public Guid UtenteId { get; set; }
    public Guid RuoloId { get; set; }
}
