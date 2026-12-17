using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Email;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Notifiche;

public record DestinatarioStaffRequest(string? Nome, string? Email, bool Attivo);

/// <summary>Anagrafica degli indirizzi staff che ricevono le notifiche dei pacchetti.</summary>
public static class DestinatariStaffEndpoints
{
    public static string? Valida(DestinatarioStaffRequest r) =>
        string.IsNullOrWhiteSpace(r.Nome) ? "Il nome è obbligatorio."
        : r.Nome.Trim().Length > 200 ? "Il nome può avere al massimo 200 caratteri."
        : string.IsNullOrWhiteSpace(r.Email) || r.Email.Trim().Length > 256 || !MotoreEmail.IndirizzoValido(r.Email.Trim()) ? "Indirizzo email non valido."
        : null;

    public static Task<bool> EmailDuplicata(AssoAsteDbContext db, string email, Guid? escludiId, CancellationToken ct)
    {
        var e = email.Trim().ToLower();
        return db.DestinatariStaff.AnyAsync(d => d.Email.ToLower() == e && d.Id != escludiId, ct);
    }

    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/api/destinatari-staff").RequireAuthorization(Permessi.NotificheDestinatariGestisci);

        g.MapGet("/", async (AssoAsteDbContext db, CancellationToken ct) =>
        {
            var collegati = (await db.ProdottiDestinatariStaff.AsNoTracking().ToListAsync(ct)).ToLookup(c => c.DestinatarioStaffId);
            var elenco = await db.DestinatariStaff.AsNoTracking().OrderByDescending(d => d.Attivo).ThenBy(d => d.Nome).ToListAsync(ct);
            return Results.Ok(elenco.Select(d => new { d.Id, d.Nome, d.Email, d.Attivo, pacchetti = collegati[d.Id].Count() }));
        });

        g.MapPost("/", async (DestinatarioStaffRequest r, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (Valida(r) is { } errore) return Results.BadRequest(new { message = errore });
            if (await EmailDuplicata(db, r.Email!, null, ct)) return Results.BadRequest(new { message = "Indirizzo già presente." });
            var d = new DestinatarioStaff { Nome = r.Nome!.Trim(), Email = r.Email!.Trim(), Attivo = r.Attivo };
            db.DestinatariStaff.Add(d);
            await db.SaveChangesAsync(ct);
            Log.Information("DestinatariStaff: {Chi} crea {Id} {Nome} {Email}", http.User.NomeAttore(), d.Id, d.Nome, d.Email);
            return Results.Ok(new { id = d.Id });
        });

        g.MapPut("/{id:guid}", async (Guid id, DestinatarioStaffRequest r, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (Valida(r) is { } errore) return Results.BadRequest(new { message = errore });
            if (await db.DestinatariStaff.FindAsync([id], ct) is not { } d) return Results.NotFound(new { message = "Destinatario non trovato." });
            if (await EmailDuplicata(db, r.Email!, id, ct)) return Results.BadRequest(new { message = "Indirizzo già presente." });
            d.Nome = r.Nome!.Trim();
            d.Email = r.Email!.Trim();
            d.Attivo = r.Attivo;
            await db.SaveChangesAsync(ct);
            Log.Information("DestinatariStaff: {Chi} modifica {Id} {Nome} {Email} attivo {Attivo}", http.User.NomeAttore(), d.Id, d.Nome, d.Email, d.Attivo);
            return Results.Ok(new { id = d.Id });
        });

        g.MapDelete("/{id:guid}", async (Guid id, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (await db.DestinatariStaff.FindAsync([id], ct) is not { } d) return Results.NotFound(new { message = "Destinatario non trovato." });
            db.DestinatariStaff.Remove(d); // i collegamenti ai pacchetti cadono per cascade
            await db.SaveChangesAsync(ct);
            Log.Information("DestinatariStaff: {Chi} elimina {Id} {Email}", http.User.NomeAttore(), d.Id, d.Email);
            return Results.NoContent();
        });
    }
}
