using System.Net.Mail;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Clienti;

/// <summary>Dati modificabili del contatto (PUT completo). Id, LegacyCrmId e AnagraficaGlobalId non sono modificabili.</summary>
public record ClienteRequest(string? Nome, string? Cognome, string? RagioneSociale, string? PartitaIva, string? CodiceFiscale, string? CodiceSdi,
    string? Email, string? Pec, string? Cellulare, string? Telefono, string? Indirizzo, string? Comune, string? Cap, string? Provincia,
    int? TipoCliente, bool Attivo);

public record ContattoScheda(Guid Id, string? Nome, string? Cognome, string? RagioneSociale, string? PartitaIva, string? CodiceFiscale, string? CodiceSdi,
    string? Email, string? Pec, string? Cellulare, string? Telefono, string? Indirizzo, string? Comune, string? Cap, string? Provincia,
    int? TipoCliente, bool Attivo, bool DaCrm);
public record RichiestaCliente(Guid Id, string Ticket, string? Titolo, string Stato, DateTime CreatoIl, string? Pagamento, string? Contratto);
/// <summary>Account dell'area personale (dbo.Anagrafica, sola lettura). Disponibile=false se la lettura legacy è fallita.</summary>
public record AreaPersonale(bool Disponibile, bool Presente, string? Username = null, bool? Attivo = null, DateTime? DataCreazione = null, int? IdAnagrafica = null);
public record SchedaCliente(ContattoScheda Contatto, List<RichiestaCliente> Richieste, AreaPersonale AreaPersonale);

/// <summary>Scheda cliente per il back-office: si modifica solo il Contatto, mai l'account dell'area personale.</summary>
public static class ClientiEndpoints
{
    // Solo indirizzo nudo con dominio puntato: il sito cerca il contatto per uguaglianza esatta dell'e-mail.
    static bool EmailNonValida(string? e) => !string.IsNullOrWhiteSpace(e)
        && !(MailAddress.TryCreate(e.Trim(), out var m) && m.Address == e.Trim() && m.Host.Contains('.'));

    public static string? Valida(ClienteRequest r) =>
        EmailNonValida(r.Email) ? "L'e-mail non è valida."
        : EmailNonValida(r.Pec) ? "La PEC non è valida."
        : null;

    static string? T(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static void Applica(Contatto c, ClienteRequest r)
    {
        c.Nome = T(r.Nome); c.Cognome = T(r.Cognome); c.RagioneSociale = T(r.RagioneSociale);
        c.PartitaIva = T(r.PartitaIva); c.CodiceFiscale = T(r.CodiceFiscale); c.CodiceSdi = T(r.CodiceSdi);
        c.Email = T(r.Email); c.Pec = T(r.Pec); c.Cellulare = T(r.Cellulare); c.Telefono = T(r.Telefono);
        c.Indirizzo = T(r.Indirizzo); c.Comune = T(r.Comune); c.Cap = T(r.Cap); c.Provincia = T(r.Provincia);
        c.TipoCliente = r.TipoCliente; c.Attivo = r.Attivo;
    }

    public static async Task<SchedaCliente?> SchedaAsync(AssoAsteDbContext db, Guid id, CancellationToken ct)
    {
        if (await db.Contatti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is not { } c) return null;

        var incidenti = await db.Incidenti.AsNoTracking().Include(i => i.Stato).Where(i => i.ContattoId == id)
            .OrderByDescending(i => i.CreatoIl).ToListAsync(ct);
        var richieste = incidenti.Select(i => new RichiestaCliente(i.Id, Richieste.RichiesteContract.TicketNumber(i), i.Titolo, i.Stato?.Nome ?? "",
            i.CreatoIl, i.StatoPagamento.ToString(), i.Contratto?.ToString())).ToList();

        return new SchedaCliente(
            new ContattoScheda(c.Id, c.Nome, c.Cognome, c.RagioneSociale, c.PartitaIva, c.CodiceFiscale, c.CodiceSdi, c.Email, c.Pec, c.Cellulare,
                c.Telefono, c.Indirizzo, c.Comune, c.Cap, c.Provincia, c.TipoCliente, c.Attivo, c.LegacyCrmId != null),
            richieste, await AreaPersonaleAsync(db, c.AnagraficaGlobalId, ct));
    }

    static async Task<AreaPersonale> AreaPersonaleAsync(AssoAsteDbContext db, Guid? globalId, CancellationToken ct)
    {
        if (globalId is not { } g) return new(true, false);
        try
        {
            // Colonne di dbo.Anagrafica non ancora verificate sul DB reale: un errore non deve far fallire la scheda.
            var a = await db.AnagraficheLegacy.AsNoTracking().Where(x => x.GlobalId == g)
                .Select(x => new { x.Id, x.Username, x.Attivo, x.DataCreazione }).FirstOrDefaultAsync(ct);
            return a is null ? new(true, false) : new(true, true, a.Username, a.Attivo, a.DataCreazione, a.Id);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Log.Warning(e, "Clienti: lettura area personale fallita per GlobalId {GlobalId}", g);
            return new(false, false);
        }
    }

    public static void MapClienti(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/clienti");

        g.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } s ? Results.Ok(s) : Results.NotFound())
            .RequireAuthorization(Permessi.ClientiVisualizza);

        g.MapPut("/{id:guid}", async (Guid id, ClienteRequest r, AssoAsteDbContext db, HttpContext http, CancellationToken ct) =>
        {
            if (Valida(r) is { } errore) return Results.BadRequest(new { message = errore });
            if (await db.Contatti.FindAsync([id], ct) is not { } c) return Results.NotFound();
            Applica(c, r);
            await db.SaveChangesAsync(ct);
            Log.Information("Clienti: {Chi} modifica {Id}", http.User.NomeAttore(), id);
            return Results.Ok(await SchedaAsync(db, id, ct));
        }).RequireAuthorization(Permessi.ClientiModifica);
    }
}
