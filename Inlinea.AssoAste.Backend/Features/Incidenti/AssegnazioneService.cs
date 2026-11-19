using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Incidenti;

/// <summary>
/// Assegnazione della pratica a chi dello staff ci lavora: una sola persona alla volta, l'ultima che agisce.
/// Ogni azione dello staff sulla pratica (nota, cambio stato, forzatura, presa in carico e quelle future) deve chiamare
/// <see cref="Assegna"/> prima del proprio SaveChanges, così l'assegnazione vale solo se l'azione riesce.
/// </summary>
public class AssegnazioneService(AssoAsteDbContext db)
{
    /// <summary>Account dello staff, o null per i token di servizio (claim allowedControllers/allowedNetworks) e i principal senza nome.</summary>
    public static string? AccountStaff(ClaimsPrincipal u) =>
        u.HasClaim(c => c.Type is ServiceTokenFilter.AllowedControllersClaim or ServiceTokenFilter.AllowedNetworksClaim)
            ? null
            : string.IsNullOrWhiteSpace(u.Identity?.Name) ? null : u.Identity.Name;

    /// <summary>Nome letto da Active Directory, altrimenti la parte dell'account dopo "DOMINIO\".</summary>
    public static string NomeMostrato(string account, string? nomeVisualizzato) =>
        !string.IsNullOrWhiteSpace(nomeVisualizzato) ? nomeVisualizzato : account[(account.LastIndexOf('\\') + 1)..];

    public async Task<string?> NomeDi(string account, CancellationToken ct)
    {
        var norm = account.ToUpper();
        return await db.UtentiApp.Where(u => u.Account.ToUpper() == norm).Select(u => u.NomeVisualizzato).FirstOrDefaultAsync(ct);
    }

    /// <summary>Assegna senza salvare; se l'assegnatario cambia scrive "Presa in carico da …" in timeline.</summary>
    public async Task Assegna(Incident incident, string account, CancellationToken ct)
    {
        if (string.Equals(incident.AssegnatoA, account, StringComparison.OrdinalIgnoreCase)) return;
        incident.AssegnatoA = account;
        incident.AssegnatoIl = DateTime.UtcNow;
        db.Attivita.Add(new Attivita
        {
            IncidentId = incident.Id,
            Tipo = TipoAttivita.Sistema,
            Origine = OrigineAttivita.Sistema,
            Autore = account,
            Oggetto = $"Presa in carico da {NomeMostrato(account, await NomeDi(account, ct))}",
        });
    }
}
