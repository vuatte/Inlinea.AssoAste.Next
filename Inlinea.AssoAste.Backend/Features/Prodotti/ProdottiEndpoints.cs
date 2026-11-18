using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Prodotti;

public record ProdottoRequest(string? Nome, int? TipoPacchetto, decimal Prezzo, decimal AliquotaIva, bool Attivo);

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
    }

    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/api/prodotti").RequireAuthorization(Permessi.ProdottiGestisci);

        g.MapGet("/", async (AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Prodotti.AsNoTracking().OrderByDescending(p => p.Attivo).ThenBy(p => p.Nome)
                .Select(p => new { p.Id, p.Nome, p.TipoPacchetto, p.Prezzo, p.AliquotaIva, p.Attivo, daCrm = p.LegacyCrmId != null })
                .ToListAsync(ct)));

        g.MapPost("/", async (ProdottoRequest r, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (Valida(r) is { } errore) return Results.BadRequest(new { message = errore });
            var p = new Prodotto { Nome = "" };
            Applica(p, r);
            db.Prodotti.Add(p);
            await db.SaveChangesAsync(ct);
            Log.Information("Prodotti: {Chi} crea {Id} {Nome}", http.User.NomeAttore(), p.Id, p.Nome);
            return Results.Ok(new { id = p.Id });
        });

        g.MapPut("/{id:guid}", async (Guid id, ProdottoRequest r, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (Valida(r) is { } errore) return Results.BadRequest(new { message = errore });
            if (await db.Prodotti.FindAsync([id], ct) is not { } p) return Results.NotFound(new { message = "Prodotto non trovato." });
            Applica(p, r);
            await db.SaveChangesAsync(ct);
            Log.Information("Prodotti: {Chi} modifica {Id} {Nome} prezzo {Prezzo} attivo {Attivo}", http.User.NomeAttore(), p.Id, p.Nome, p.Prezzo, p.Attivo);
            return Results.Ok(new { id = p.Id });
        });
    }
}
