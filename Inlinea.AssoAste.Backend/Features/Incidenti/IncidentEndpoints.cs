using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Incidenti;

public record NotaRequest(string Testo);
public record EventoRequest(string Evento);
public record ForzaRequest(int StatoId, string Motivo);

public static class IncidentEndpoints
{
    public static void MapIncidenti(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/incidenti").RequireAuthorization()
            .WithMetadata(new Security.ServiceResource("incidenti")).AddEndpointFilter<Security.ServiceTokenFilter>();

        g.MapGet("/stati", async (AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Stati.OrderBy(s => s.Id).Select(s => new { s.Id, s.Codice, s.Nome, s.Finale }).ToListAsync(ct)));

        // Elenco per il Client: filtro per stato e ricerca libera, paginazione lato server.
        g.MapGet("/", async (int? statoId, string? q, int? page, int? pageSize, AssoAsteDbContext db, CancellationToken ct) =>
        {
            var size = Math.Clamp(pageSize ?? 25, 1, 100);
            var query = db.Incidenti.AsNoTracking().AsQueryable();
            if (statoId is { } s) query = query.Where(i => i.StatoId == s);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var t = q.Trim();
                query = query.Where(i => (i.Titolo != null && i.Titolo.Contains(t)) || (i.TicketNumberCrm != null && i.TicketNumberCrm.Contains(t))
                    || (i.Contatto!.Email != null && i.Contatto.Email.Contains(t)) || (i.Contatto.Cognome != null && i.Contatto.Cognome.Contains(t))
                    || (i.Contatto.RagioneSociale != null && i.Contatto.RagioneSociale.Contains(t)) || i.Numero.ToString() == t);
            }
            var total = await query.CountAsync(ct);
            var rows = await query.OrderByDescending(i => i.CreatoIl).Skip(((page ?? 1) - 1) * size).Take(size)
                .Select(i => new
                {
                    i.Id, i.Numero, i.TicketNumberCrm, i.Titolo, i.StatoId, Stato = i.Stato!.Nome, i.CreatoIl, i.StatoPagamento, i.Contratto, i.ContattoId,
                    Contatto = ((i.Contatto!.Cognome ?? "") + " " + (i.Contatto.Nome ?? "")).Trim() + (i.Contatto.RagioneSociale != null ? " " + i.Contatto.RagioneSociale : ""),
                }).ToListAsync(ct);
            return Results.Ok(new { total, items = rows.Select(r => new { r.Id, Ticket = r.TicketNumberCrm ?? $"CAS-{r.Numero:D5}", r.Titolo, r.StatoId, r.Stato, r.CreatoIl, Pagamento = r.StatoPagamento.ToString(), Contratto = r.Contratto?.ToString(), r.Contatto, r.ContattoId }) });
        });

        // Dettaglio con le azioni staff disponibili dallo stato attuale.
        g.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
        {
            var i = await db.Incidenti.AsNoTracking().Include(x => x.Contatto).Include(x => x.Stato).Include(x => x.Righe).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (i is null) return Results.NotFound();
            var azioni = await db.Transizioni.Where(t => t.DaStatoId == i.StatoId && !t.Automatica).Select(t => t.Evento).ToListAsync(ct);
            return Results.Ok(new
            {
                i.Id, Ticket = Richieste.RichiesteContract.TicketNumber(i), i.Titolo, i.Descrizione, i.StatoId, Stato = i.Stato!.Nome, i.CreatoIl,
                Pagamento = i.StatoPagamento.ToString(), PreferenzaPagamento = i.PreferenzaPagamento?.ToString(), MetodoPagamento = i.MetodoPagamento?.ToString(),
                Contratto = i.Contratto?.ToString(), NotificaPostFirma = i.NotificaPostFirma?.ToString(),
                i.NumeroProcedura, i.AnnoProcedura, i.Lotto, i.IdAsta, i.TerminePresentazioneOfferte,
                Contatto = new { i.Contatto!.Id, i.Contatto.Nome, i.Contatto.Cognome, i.Contatto.RagioneSociale, i.Contatto.Email, i.Contatto.Cellulare, i.Contatto.Pec },
                Righe = i.Righe.Select(r => new { r.Nome, r.Prezzo, r.AliquotaIva, r.Sconto, r.Quantita }),
                Azioni = azioni,
            });
        });

        g.MapGet("/{id:guid}/timeline", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await db.Incidenti.AnyAsync(i => i.Id == id, ct)
                ? Results.Ok(await db.Attivita.Where(a => a.IncidentId == id).OrderByDescending(a => a.Data)
                    .Select(a => new { a.Id, a.Tipo, a.Direzione, a.Autore, a.Data, a.Oggetto, a.Corpo, a.Origine }).ToListAsync(ct))
                : Results.NotFound());

        g.MapPost("/{id:guid}/note", async (Guid id, NotaRequest r, ClaimsPrincipal u, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(r.Testo))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["testo"] = ["Il testo della nota e' obbligatorio."] });
            if (!await db.Incidenti.AnyAsync(i => i.Id == id, ct)) return Results.NotFound();
            var nota = new Attivita { IncidentId = id, Tipo = TipoAttivita.Nota, Autore = u.Identity?.Name, Corpo = r.Testo.Trim() };
            db.Attivita.Add(nota);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/incidenti/{id}/timeline", new { nota.Id });
        });

        // Evento dello staff (es. LavorazioneIniziata, Completata, Annullata).
        g.MapPost("/{id:guid}/stato", (Guid id, EventoRequest r, ClaimsPrincipal u, IncidentStateService s, CancellationToken ct) =>
            Esegui(async () => Results.Ok(new { stato = (await s.Applica(id, r.Evento, u.Identity?.Name ?? "staff", manuale: true, ct: ct)).Codice })));

        g.MapPost("/{id:guid}/stato/forza", (Guid id, ForzaRequest r, ClaimsPrincipal u, IncidentStateService s, CancellationToken ct) =>
            Esegui(async () => Results.Ok(new { stato = (await s.Forza(id, r.StatoId, r.Motivo, u.Identity?.Name ?? "staff", ct)).Codice })));
    }

    static async Task<IResult> Esegui(Func<Task<IResult>> azione)
    {
        try { return await azione(); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (TransizioneNonValidaException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict); }
    }
}
