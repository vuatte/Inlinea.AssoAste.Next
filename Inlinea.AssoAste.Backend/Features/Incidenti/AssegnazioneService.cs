using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Incidenti;

/// <summary>
/// Assegnazione della pratica a chi dello staff la segue: più persone alla pari.
/// Ogni azione dello staff sulla pratica (nota, cambio stato, forzatura, contratto/pagamento e quelle future) deve chiamare
/// <see cref="AssegnaSeLibera"/> prima del proprio SaveChanges: così una pratica di nessuno diventa di chi agisce, senza togliere
/// la pratica a chi la segue già. Nessun metodo salva: l'assegnazione vale solo se l'azione del chiamante riesce.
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

    /// <summary>Account come registrato in UtentiApp (confronto senza maiuscole/minuscole), o null se vuoto, sconosciuto o disattivato.</summary>
    public async Task<string?> AccountStaffValido(string? account, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(account)) return null;
        var norm = account.Trim().ToUpper();
        return await db.UtentiApp.Where(u => u.Attivo && u.Account.ToUpper() == norm).Select(u => u.Account).FirstOrDefaultAsync(ct);
    }

    async Task<string> Nome(string account, CancellationToken ct) => NomeMostrato(account, await NomeDi(account, ct));

    /// <summary>Assegnatari attuali: salvati e non rimossi, più quelli aggiunti e non ancora salvati.</summary>
    async Task<List<IncidentAssegnatario>> Attuali(Guid incidentId, CancellationToken ct)
    {
        var salvati = await db.IncidentAssegnatari.Where(a => a.IncidentId == incidentId).ToListAsync(ct);
        var inSospeso = db.ChangeTracker.Entries<IncidentAssegnatario>()
            .Where(e => e.State == EntityState.Added && e.Entity.IncidentId == incidentId).Select(e => e.Entity);
        return salvati.Where(a => db.Entry(a).State != EntityState.Deleted).Concat(inSospeso).Distinct().ToList();
    }

    void Timeline(Incident incident, string autore, string oggetto) =>
        db.Attivita.Add(new Attivita { IncidentId = incident.Id, Tipo = TipoAttivita.Sistema, Origine = OrigineAttivita.Sistema, Autore = autore, Oggetto = oggetto });

    /// <summary>Assegna a chi agisce solo se la pratica non è di nessuno.</summary>
    public async Task AssegnaSeLibera(Incident incident, string account, CancellationToken ct)
    {
        if ((await Attuali(incident.Id, ct)).Count == 0) await Aggiungi(incident, account, account, ct);
    }

    /// <summary>Aggiunge <paramref name="account"/> agli assegnatari; false se c'è già. <paramref name="autore"/> = chi agisce.</summary>
    public async Task<bool> Aggiungi(Incident incident, string account, string autore, CancellationToken ct)
    {
        if ((await Attuali(incident.Id, ct)).Any(a => a.Account.Equals(account, StringComparison.OrdinalIgnoreCase))) return false;
        db.IncidentAssegnatari.Add(new IncidentAssegnatario { IncidentId = incident.Id, Account = account });
        Timeline(incident, autore, account.Equals(autore, StringComparison.OrdinalIgnoreCase)
            ? $"Presa in carico da {await Nome(account, ct)}"
            : $"{await Nome(account, ct)} aggiunto da {await Nome(autore, ct)}");
        return true;
    }

    /// <summary>Toglie <paramref name="account"/> dagli assegnatari; false se non c'era.</summary>
    public async Task<bool> Rimuovi(Incident incident, string account, string autore, CancellationToken ct)
    {
        var riga = (await Attuali(incident.Id, ct)).FirstOrDefault(a => a.Account.Equals(account, StringComparison.OrdinalIgnoreCase));
        if (riga is null) return false;
        db.IncidentAssegnatari.Remove(riga);
        Timeline(incident, autore, riga.Account.Equals(autore, StringComparison.OrdinalIgnoreCase)
            ? $"{await Nome(riga.Account, ct)} ha lasciato la pratica"
            : $"{await Nome(riga.Account, ct)} rimosso da {await Nome(autore, ct)}");
        return true;
    }
}
