using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Notifiche;

public record GruppoStaff(IReadOnlyList<string> Indirizzi, IReadOnlyList<IncidentRiga> Righe);

public record Smistamento(IReadOnlyList<GruppoStaff> Gruppi, IReadOnlyList<string> Scoperte)
{
    public IReadOnlyList<string> Tutti => Gruppi.SelectMany(g => g.Indirizzi).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}

/// <summary>Chi avvisa per una richiesta: i destinatari staff attivi dei pacchetti acquistati, un gruppo per insieme di indirizzi.</summary>
public static class SmistamentoStaff
{
    public static async Task<Smistamento> Calcola(AssoAsteDbContext db, Guid incidentId, CancellationToken ct)
    {
        var righe = await db.IncidentRighe.AsNoTracking().Where(r => r.IncidentId == incidentId).OrderBy(r => r.Nome).ToListAsync(ct);
        var ids = righe.Where(r => r.ProdottoId != null).Select(r => r.ProdottoId!.Value).Distinct().ToList();
        var bollo = (await db.Prodotti.AsNoTracking().Where(p => ids.Contains(p.Id) && p.BolloDigitale).Select(p => p.Id).ToListAsync(ct)).ToHashSet();
        var indirizzi = (await (from l in db.ProdottiDestinatariStaff.AsNoTracking()
                                join d in db.DestinatariStaff.AsNoTracking() on l.DestinatarioStaffId equals d.Id
                                where d.Attivo && ids.Contains(l.ProdottoId)
                                select new { l.ProdottoId, d.Email }).ToListAsync(ct))
            .ToLookup(x => x.ProdottoId, x => x.Email.Trim().ToLowerInvariant());

        var scoperte = new List<string>();
        var gruppi = new List<(string Chiave, List<string> Indirizzi, List<IncidentRiga> Righe)>();
        foreach (var r in righe)
        {
            if (r.ProdottoId is { } p && bollo.Contains(p)) continue;
            var set = r.ProdottoId is { } pid ? indirizzi[pid].Distinct().Order().ToList() : [];
            if (set.Count == 0) { scoperte.Add(r.Nome); continue; }
            var chiave = string.Join(";", set);
            var g = gruppi.FirstOrDefault(x => x.Chiave == chiave);
            if (g.Righe is null) gruppi.Add(g = (chiave, set, []));
            g.Righe.Add(r);
        }
        return new Smistamento(gruppi.Select(g => new GruppoStaff(g.Indirizzi, g.Righe)).ToList(), scoperte);
    }

    /// <summary>Con <paramref name="avviso"/> (avviso interno non recapitabile) scrive sempre, così il testo non va perso; senza, è un no-op a lista vuota.</summary>
    public static async Task SegnalaScoperte(AssoAsteDbContext db, Guid incidentId, IReadOnlyList<string> scoperte, CancellationToken ct, string? avviso = null)
    {
        if (scoperte.Count == 0 && avviso is null) return;
        var mancanti = scoperte.Count > 0 ? "Nessun destinatario configurato per: " + string.Join(", ", scoperte.Distinct()) : "Nessun destinatario configurato per i pacchetti della richiesta";
        Log.Warning("Richiesta {Id}: notifica allo staff non inviata. {Mancanti} {Avviso}", incidentId, mancanti, avviso);
        db.Attivita.Add(new Attivita
        {
            IncidentId = incidentId, Tipo = TipoAttivita.Sistema, Origine = OrigineAttivita.Sistema, Autore = "Sistema",
            Oggetto = "Notifica allo staff non inviata", Corpo = avviso is null ? mancanti : $"{avviso}\n{mancanti}",
        });
        await db.SaveChangesAsync(ct);
    }

    public static string LinkScheda(IConfiguration cfg, Guid incidentId) =>
        cfg["Acquisto:UrlBackOffice"] is { Length: > 0 } bo ? $"{bo.TrimEnd('/')}/#/richieste/{incidentId}" : "";
}
