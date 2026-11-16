using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Inlinea.AssoAste.Backend.Features.Accessi;

public record Accesso(Guid UtenteId, string Account, string? Nome, IReadOnlySet<string> Ruoli, IReadOnlySet<string> Permessi);

public interface IAccessoService
{
    /// <summary>Risolve (creando al primo accesso) l'utente applicativo; null se disattivato.</summary>
    Task<Accesso?> RisolviAsync(string account, CancellationToken ct);
}

public class AccessoService(AssoAsteDbContext db, IMemoryCache cache, IConfiguration cfg, TimeProvider clock, INomeResolver? nomi = null) : IAccessoService
{
    static readonly TimeSpan Durata = TimeSpan.FromSeconds(60);

    // Il valore porta la propria scadenza (letta da TimeProvider) cosi' la cache e' testabile senza orologio reale.
    record Voce(Accesso? Accesso, DateTimeOffset Scade);

    // shortcut: cache in memoria di processo (un solo nodo IIS), usare cache distribuita se si scala
    public async Task<Accesso?> RisolviAsync(string account, CancellationToken ct)
    {
        account = account.Trim();
        var norm = account.ToUpperInvariant();
        var chiave = "accesso:" + norm;
        var ora = clock.GetUtcNow();
        if (cache.TryGetValue(chiave, out Voce? v) && v!.Scade > ora) return v.Accesso;

        var bootstrap = (cfg.GetSection("Auth:BootstrapAdmins").Get<string[]>() ?? []).Any(b => b.Trim().ToUpperInvariant() == norm);
        Task<UtenteApp?> Carica() => db.UtentiApp.Include(x => x.Ruoli).FirstOrDefaultAsync(x => x.Account.ToUpper() == norm, ct);
        var u = await Carica();
        if (u is null)
        {
            u = new UtenteApp { Account = account };
            u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = Ruolo.UserId });
            db.UtentiApp.Add(u);
        }
        if (bootstrap && u.Ruoli.All(r => r.RuoloId != Ruolo.AdminId))
            u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = Ruolo.AdminId });
        if (u.Attivo) u.UltimoAccesso = ora.UtcDateTime; // una sola volta per scadenza di cache
        CompletaNome(u, account);

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            // Primo accesso concorrente (indice univoco su Account, o stesso ruolo aggiunto due volte): l'altra richiesta ha vinto, rileggo UNA volta.
            db.ChangeTracker.Clear();
            u = await Carica() ?? throw new InvalidOperationException($"Conflitto di salvataggio per {account} ma l'utente non esiste.");
        }

        var accesso = u.Attivo ? await CostruisciAsync(u, ct) : null;
        cache.Set(chiave, new Voce(accesso, ora + Durata), Durata);
        return accesso;
    }

    // Il nome si chiede alla directory solo finche' manca: una volta salvato non si rilegge (shortcut: nome non aggiornato se cambia in AD, aggiungere un refresh periodico).
    void CompletaNome(UtenteApp u, string account)
    {
        if (nomi is null || !string.IsNullOrWhiteSpace(u.NomeVisualizzato)) return;
        try
        {
            var nome = nomi.Risolvi(account)?.Trim();
            // Account senza nome in AD: ripiego sull'account, cosi' non si interroga la directory a ogni scadenza di cache.
            u.NomeVisualizzato = string.IsNullOrEmpty(nome) ? account : nome.Length > 200 ? nome[..200] : nome;
        }
        catch (Exception e)
        {
            // Directory non raggiungibile: il login non deve fallire, si riprova alla prossima scadenza di cache.
            Serilog.Log.Warning(e, "Nome non risolto da Active Directory per {Account}", account);
        }
    }

    async Task<Accesso> CostruisciAsync(UtenteApp u, CancellationToken ct)
    {
        var ids = u.Ruoli.Select(r => r.RuoloId).ToList();
        var ruoli = await db.Ruoli.Where(r => ids.Contains(r.Id)).Select(r => r.Nome).ToListAsync(ct);
        var permessi = await db.RuoliPermessi.Where(p => ids.Contains(p.RuoloId)).Select(p => p.Permesso).ToListAsync(ct);
        return new Accesso(u.Id, u.Account, u.NomeVisualizzato, ruoli.ToHashSet(), permessi.ToHashSet());
    }
}
