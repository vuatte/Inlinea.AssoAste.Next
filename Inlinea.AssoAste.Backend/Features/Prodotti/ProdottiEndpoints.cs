using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Prodotti;

public record ComponenteRequest(Guid ProdottoId, int Quantita);
/// <summary>Componenti null = lasciati come sono; lista vuota = il prodotto non è (più) un bundle.</summary>
public record ProdottoRequest(string? Nome, int? TipoPacchetto, decimal Prezzo, decimal AliquotaIva, bool Attivo, List<ComponenteRequest>? Componenti = null,
    bool RichiedeBollo = false, bool BolloDigitale = false, List<Guid>? DestinatariStaffIds = null);

/// <summary>Catalogo prodotti per lo staff. Niente eliminazione: le righe delle richieste puntano al prodotto (FK Restrict), si disattiva.</summary>
public static class ProdottiEndpoints
{
    // Valori dell'option set CRM var_tipopacchetto (famiglia del prodotto); null = nessuna famiglia (es. bollo).
    public static readonly int?[] TipiPacchetto = [null, 806350000, 806350001];

    public static string? Valida(ProdottoRequest r) =>
        string.IsNullOrWhiteSpace(r.Nome) ? "Il nome è obbligatorio."
        : r.Nome.Trim().Length > 200 ? "Il nome può avere al massimo 200 caratteri."
        : r.Prezzo < 0 ? "Il prezzo non può essere negativo."
        : r.AliquotaIva is < 0 or > 100 ? "L'aliquota IVA deve essere tra 0 e 100."
        : !TipiPacchetto.Contains(r.TipoPacchetto) ? "Tipo pacchetto non valido."
        : null;

    static void Applica(Prodotto p, ProdottoRequest r)
    {
        p.Nome = r.Nome!.Trim();
        p.TipoPacchetto = r.TipoPacchetto;
        p.Prezzo = r.Prezzo;
        p.AliquotaIva = r.AliquotaIva;
        p.Attivo = r.Attivo;
        p.RichiedeBollo = r.RichiedeBollo;
        p.BolloDigitale = r.BolloDigitale;
    }

    /// <summary>L'acquisto aggiunge "il" Bollo Digitale: ne può esistere uno solo attivo.</summary>
    public static async Task<string?> ValidaBollo(AssoAsteDbContext db, Guid id, ProdottoRequest r, CancellationToken ct) =>
        r.BolloDigitale && r.Attivo && await db.Prodotti.AnyAsync(p => p.BolloDigitale && p.Attivo && p.Id != id, ct)
            ? "Esiste già un prodotto Bollo Digitale attivo." : null;

    /// <summary>Allinea i componenti del bundle alla lista richiesta (senza salvare). Restituisce l'errore, o null.</summary>
    public static async Task<string?> ApplicaComponenti(AssoAsteDbContext db, Guid bundleId, List<ComponenteRequest>? richiesti, CancellationToken ct)
    {
        if (richiesti is null) return null;
        if (richiesti.Any(c => c.Quantita < 1)) return "La quantità di ogni componente deve essere almeno 1.";
        if (richiesti.Any(c => c.ProdottoId == bundleId)) return "Un bundle non può contenere sé stesso.";
        if (richiesti.Select(c => c.ProdottoId).Distinct().Count() != richiesti.Count) return "Lo stesso prodotto è indicato più volte tra i componenti.";

        var ids = richiesti.Select(c => c.ProdottoId).ToList();
        if (await db.Prodotti.CountAsync(p => ids.Contains(p.Id), ct) != ids.Count) return "Uno dei componenti non esiste.";
        // Un solo livello: i componenti non possono essere bundle, e un bundle non può essere componente di altri.
        if (await db.ProdottiComponenti.AnyAsync(c => ids.Contains(c.BundleId), ct)) return "Un bundle non può essere componente di un altro bundle.";
        if (richiesti.Count > 0 && await db.ProdottiComponenti.AnyAsync(c => c.ComponenteId == bundleId, ct))
            return "Questo prodotto è componente di un altro bundle: non può diventare a sua volta un bundle.";

        var attuali = await db.ProdottiComponenti.Where(c => c.BundleId == bundleId).ToListAsync(ct);
        db.ProdottiComponenti.RemoveRange(attuali.Where(a => !ids.Contains(a.ComponenteId)));
        foreach (var r in richiesti)
        {
            // Aggiorna sul posto quelli già presenti: così i componenti importati conservano il LegacyCrmId.
            if (attuali.FirstOrDefault(a => a.ComponenteId == r.ProdottoId) is { } a) a.Quantita = r.Quantita;
            else db.ProdottiComponenti.Add(new ProdottoComponente { BundleId = bundleId, ComponenteId = r.ProdottoId, Quantita = r.Quantita });
        }
        return null;
    }

    /// <summary>Allinea i destinatari staff del pacchetto alla lista richiesta (senza salvare). Restituisce l'errore, o null.</summary>
    public static async Task<string?> ApplicaDestinatari(AssoAsteDbContext db, Guid prodottoId, List<Guid>? ids, CancellationToken ct)
    {
        if (ids is null) return null;
        ids = ids.Distinct().ToList();
        // Ammessi anche i disattivati: si mantiene la configurazione.
        if (await db.DestinatariStaff.CountAsync(d => ids.Contains(d.Id), ct) != ids.Count) return "Uno dei destinatari non esiste.";

        var attuali = await db.ProdottiDestinatariStaff.Where(x => x.ProdottoId == prodottoId).ToListAsync(ct);
        db.ProdottiDestinatariStaff.RemoveRange(attuali.Where(a => !ids.Contains(a.DestinatarioStaffId)));
        foreach (var id in ids.Where(i => attuali.All(a => a.DestinatarioStaffId != i)))
            db.ProdottiDestinatariStaff.Add(new ProdottoDestinatarioStaff { ProdottoId = prodottoId, DestinatarioStaffId = id });
        return null;
    }

    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/api/prodotti").RequireAuthorization(Permessi.ProdottiGestisci);

        g.MapGet("/", async (AssoAsteDbContext db, CancellationToken ct) =>
        {
            var componenti = (await db.ProdottiComponenti.AsNoTracking().ToListAsync(ct)).ToLookup(c => c.BundleId);
            var destinatari = (await db.ProdottiDestinatariStaff.AsNoTracking().ToListAsync(ct)).ToLookup(x => x.ProdottoId);
            var prodotti = await db.Prodotti.AsNoTracking().OrderByDescending(p => p.Attivo).ThenBy(p => p.Nome).ToListAsync(ct);
            return Results.Ok(prodotti.Select(p => new
            {
                p.Id, p.Nome, p.TipoPacchetto, p.Prezzo, p.AliquotaIva, p.Attivo, p.RichiedeBollo, p.BolloDigitale, daCrm = p.LegacyCrmId != null,
                componenti = componenti[p.Id].Select(c => new { prodottoId = c.ComponenteId, quantita = c.Quantita }),
                destinatariStaff = destinatari[p.Id].Select(x => x.DestinatarioStaffId).ToArray(),
            }));
        });

        g.MapPost("/", async (ProdottoRequest r, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (Valida(r) is { } errore) return Results.BadRequest(new { message = errore });
            var p = new Prodotto { Nome = "" };
            if (await ValidaBollo(db, p.Id, r, ct) is { } erroreBollo) return Results.BadRequest(new { message = erroreBollo });
            Applica(p, r);
            if (await ApplicaComponenti(db, p.Id, r.Componenti, ct) is { } erroreComp) return Results.BadRequest(new { message = erroreComp });
            if (await ApplicaDestinatari(db, p.Id, r.DestinatariStaffIds, ct) is { } erroreDest) return Results.BadRequest(new { message = erroreDest });
            db.Prodotti.Add(p);
            await db.SaveChangesAsync(ct);
            Log.Information("Prodotti: {Chi} crea {Id} {Nome} componenti {N}", http.User.NomeAttore(), p.Id, p.Nome, r.Componenti?.Count ?? 0);
            return Results.Ok(new { id = p.Id });
        });

        g.MapPut("/{id:guid}", async (Guid id, ProdottoRequest r, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (Valida(r) is { } errore) return Results.BadRequest(new { message = errore });
            if (await db.Prodotti.FindAsync([id], ct) is not { } p) return Results.NotFound(new { message = "Prodotto non trovato." });
            if (await ValidaBollo(db, id, r, ct) is { } erroreBollo) return Results.BadRequest(new { message = erroreBollo });
            Applica(p, r);
            if (await ApplicaComponenti(db, id, r.Componenti, ct) is { } erroreComp) return Results.BadRequest(new { message = erroreComp });
            if (await ApplicaDestinatari(db, id, r.DestinatariStaffIds, ct) is { } erroreDest) return Results.BadRequest(new { message = erroreDest });
            await db.SaveChangesAsync(ct);
            Log.Information("Prodotti: {Chi} modifica {Id} {Nome} prezzo {Prezzo} attivo {Attivo} componenti {N}",
                http.User.NomeAttore(), p.Id, p.Nome, p.Prezzo, p.Attivo, r.Componenti?.Count);
            return Results.Ok(new { id = p.Id });
        });
    }
}
