using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Notifiche;

public record NotificaStaffRequest(List<Guid>? DestinatariIds, string? Oggetto, string? Corpo);
public record NotificaStaffDestinatario(Guid Id, string Nome, string Email, bool Preselezionato);
public record NotificaStaffScheda(string Oggetto, string Corpo, bool Attivo, IReadOnlyList<NotificaStaffDestinatario> Destinatari);
public record NotificaStaffEsito(IReadOnlyList<string> Destinatari);
public record NotificaStaffErrore(string Message);

/// <summary>Notifica a richiesta: l'operatore sceglie tra i destinatari staff attivi e può modificare il testo.</summary>
public static class NotificaStaffEndpoints
{
    const string Codice = "richiesta-notifica-staff";

    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/incidenti/{id:guid}").RequireAuthorization(Permessi.RichiesteGestisci);
        g.MapGet("/notifica-staff", (Guid id, ClaimsPrincipal u, AssoAsteDbContext db, EmailService email, IConfiguration cfg, CancellationToken ct) => Leggi(id, u, db, email, cfg, ct));
        g.MapPost("/notifica-staff", (Guid id, NotificaStaffRequest r, ClaimsPrincipal u, AssoAsteDbContext db, EmailService email, IConfiguration cfg, CancellationToken ct) => Invia(id, r, u, db, email, cfg, ct));
    }

    static async Task<ContestoEmail?> Contesto(Guid id, ClaimsPrincipal u, AssoAsteDbContext db, IConfiguration cfg, CancellationToken ct)
    {
        var c = await ValoriDaRichiesta.Carica(db, id, CatalogoEmail.Esempio(CatalogoEmail.Trova(Codice)!), ct);
        if (c is null) return null;
        var valori = new Dictionary<string, string?>(c.Valori) { ["Link.SchedaRichiesta"] = SmistamentoStaff.LinkScheda(cfg, id), ["Operatore.Nome"] = u.NomeAttore() };
        return c with { Valori = valori, Autore = u.Identity?.Name };
    }

    public static async Task<IResult> Leggi(Guid id, ClaimsPrincipal u, AssoAsteDbContext db, EmailService email, IConfiguration cfg, CancellationToken ct)
    {
        if (await Contesto(id, u, db, cfg, ct) is not { } c) return TypedResults.NotFound();
        var (oggetto, corpo, attivo) = await email.Precompila(Codice, c, ct);
        var scelti = (await SmistamentoStaff.Calcola(db, id, ct)).Tutti.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var elenco = (await db.DestinatariStaff.AsNoTracking().Where(d => d.Attivo).OrderBy(d => d.Nome).ToListAsync(ct))
            .Select(d => new NotificaStaffDestinatario(d.Id, d.Nome, d.Email, scelti.Contains(d.Email.Trim()))).ToList();
        return TypedResults.Ok(new NotificaStaffScheda(oggetto, corpo, attivo, elenco));
    }

    public static async Task<IResult> Invia(Guid id, NotificaStaffRequest r, ClaimsPrincipal u, AssoAsteDbContext db, EmailService email, IConfiguration cfg, CancellationToken ct)
    {
        if (await Contesto(id, u, db, cfg, ct) is not { } c) return TypedResults.NotFound();
        var ids = r.DestinatariIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0) return Errore("Scegliere almeno un destinatario.");
        if (string.IsNullOrWhiteSpace(r.Oggetto)) return Errore("L'oggetto è obbligatorio.");
        if (r.Oggetto.Trim().Length > 500) return Errore("L'oggetto può avere al massimo 500 caratteri.");
        // Solo destinatari staff esistenti e attivi: mai indirizzi liberi dal client.
        var scelti = await db.DestinatariStaff.AsNoTracking().Where(d => d.Attivo && ids.Contains(d.Id)).ToListAsync(ct);
        if (scelti.Count != ids.Count) return Errore("Destinatario non più disponibile: ricarica la finestra.");

        var valori = new Dictionary<string, string?>(c.Valori) { ["Staff.Destinatari"] = string.Join(";", scelti.Select(d => d.Email.Trim())) };
        // A forzato: i destinatari li sceglie l'operatore anche se il modello è stato cambiato.
        var bozza = (await email.TestoSalvato(Codice, ct)) with { A = "{{Staff.Destinatari}}", Oggetto = r.Oggetto.Trim(), Corpo = r.Corpo ?? "" };
        try
        {
            var esito = await email.Invia(Codice, c with { Valori = valori }, ct, bozza);
            return esito.Inviata ? TypedResults.Ok(new NotificaStaffEsito(esito.Destinatari)) : Errore(esito.Avviso ?? "Email non inviata.");
        }
        catch (InvalidOperationException ex)
        {
            // Contenuto o configurazione (indirizzo non valido, dirottamento di test, allegato mancante): l'operatore può leggerlo.
            Log.Error(ex, "Notifica staff per la richiesta {Id} non inviata", id);
            return Errore(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or System.Net.Sockets.SocketException or MailKit.ProtocolException or MailKit.ServiceNotConnectedException or MailKit.ServiceNotAuthenticatedException or MailKit.CommandException)
        {
            Log.Error(ex, "Notifica staff per la richiesta {Id}: errore di trasporto", id);
            return TypedResults.Json(new NotificaStaffErrore(ex.Message), statusCode: StatusCodes.Status502BadGateway);
        }
    }

    static BadRequest<NotificaStaffErrore> Errore(string m) => TypedResults.BadRequest(new NotificaStaffErrore(m));
}
