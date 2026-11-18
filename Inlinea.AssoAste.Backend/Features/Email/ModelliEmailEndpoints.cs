using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Security;
using MimeKit;

namespace Inlinea.AssoAste.Backend.Features.Email;

public record AnteprimaRequest(TestoEmail? Testo, Guid? IncidentId);
public record ProvaRequest(TestoEmail? Testo, Guid? IncidentId, string Indirizzo);
public record InviaEmailRequest(string Codice, Dictionary<string, string?>? Valori, Dictionary<string, List<RigaElenco>>? Elenchi, Guid? IncidentId);

public static class ModelliEmailEndpoints
{
    static IResult Risposta(Esito e) => e.Codice switch
    {
        EsitoCodice.Ok => Results.Ok(new { id = e.Id }),
        EsitoCodice.NonValido => Results.BadRequest(new { message = e.Messaggio }),
        EsitoCodice.NonTrovato => Results.NotFound(new { message = e.Messaggio }),
        _ => Results.Json(new { message = e.Messaggio }, statusCode: StatusCodes.Status409Conflict),
    };

    static IResult Errore(string m) => Results.BadRequest(new { message = m });

    /// <summary>Contesto di esempio del modello, oppure i dati di una richiesta reale (null se la richiesta non esiste).</summary>
    static async Task<ContestoEmail?> Contesto(AssoAsteDbContext db, DefinizioneEmail d, Guid? incidentId, ClaimsPrincipal user, CancellationToken ct)
    {
        var esempio = CatalogoEmail.Esempio(d) with { Autore = user.NomeAttore() };
        return incidentId is { } id ? await ValoriDaRichiesta.Carica(db, id, esempio, ct) : esempio;
    }

    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/api/modelli-email").RequireAuthorization(Permessi.ModelliEmailGestisci);

        g.MapGet("/", (GestioneModelliEmail s, CancellationToken ct) => s.Elenco(ct));

        g.MapGet("/{codice}", async (string codice, GestioneModelliEmail s, CancellationToken ct) =>
            await s.Dettaglio(codice, ct) is { } d ? Results.Ok(d) : Results.NotFound());

        g.MapPut("/{codice}", async (string codice, SalvaModelloRequest req, GestioneModelliEmail s, ClaimsPrincipal user, CancellationToken ct) =>
            Risposta(await s.Salva(codice, req, user.NomeAttore(), ct)));

        g.MapPost("/{codice}/ripristina", async (string codice, GestioneModelliEmail s, ClaimsPrincipal user, CancellationToken ct) =>
            Risposta(await s.Ripristina(codice, user.NomeAttore(), ct)));

        g.MapPost("/{codice}/allegati", async (string codice, IFormFile file, GestioneModelliEmail s, ClaimsPrincipal user, CancellationToken ct) =>
        {
            await using var stream = file.OpenReadStream();
            return Risposta(await s.CaricaAllegato(codice, file.FileName, file.ContentType, stream, file.Length, user.NomeAttore(), ct));
        }).DisableAntiforgery();

        g.MapGet("/{codice}/allegati/{id:guid}", async (string codice, Guid id, GestioneModelliEmail s, CancellationToken ct) =>
            await s.ApriAllegato(codice, id, ct) is { } a
                ? Results.File(a.Stream, a.Mime ?? "application/octet-stream", a.NomeFile)
                : Results.NotFound());

        g.MapDelete("/{codice}/allegati/{id:guid}", async (string codice, Guid id, GestioneModelliEmail s, CancellationToken ct) =>
            Risposta(await s.EliminaAllegato(codice, id, ct)));

        g.MapPost("/{codice}/anteprima", async (string codice, AnteprimaRequest req, EmailService email, AssoAsteDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (CatalogoEmail.Trova(codice) is not { } d) return Results.NotFound();
            if (await Contesto(db, d, req.IncidentId, user, ct) is not { } c) return Results.NotFound(new { message = "Richiesta non trovata." });
            try
            {
                var e = await email.Anteprima(codice, req.Testo, c, ct);
                return Results.Ok(new { e.Oggetto, e.Html, e.A, e.Cc, e.Ccn, e.Testo });
            }
            catch (InvalidOperationException ex) { return Errore(ex.Message); }
        });

        g.MapPost("/{codice}/prova", async (string codice, ProvaRequest req, EmailService email, AssoAsteDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            if (CatalogoEmail.Trova(codice) is not { } d) return Results.NotFound();
            if (!MailboxAddress.TryParse(req.Indirizzo?.Trim() ?? "", out _)) return Errore("Indirizzo email non valido.");
            if (await Contesto(db, d, req.IncidentId, user, ct) is not { } c) return Results.NotFound(new { message = "Richiesta non trovata." });
            try { return Results.Ok(await email.InviaProva(codice, req.Testo, c, req.Indirizzo!, ct)); }
            catch (InvalidOperationException ex) { return Errore(ex.Message); }
        });

        // Per il sito (token di servizio, risorsa "email"): dati strutturati, mai HTML dall'esterno.
        app.MapPost("/api/email/invia", async (InviaEmailRequest req, EmailService email, CancellationToken ct) =>
        {
            var c = new ContestoEmail(
                req.Valori ?? [],
                (req.Elenchi ?? []).ToDictionary(x => x.Key, x => (IReadOnlyList<RigaElenco>)x.Value),
                req.IncidentId, null, "Sito");
            try { return Results.Ok(await email.Invia(req.Codice, c, ct)); }
            catch (ArgumentException ex) { return Errore(ex.Message); }
            catch (InvalidOperationException ex) { return Errore(ex.Message); }
        }).RequireAuthorization(ServiceTokenFilter.PolicySoloServizio).WithMetadata(new ServiceResource("email")).AddEndpointFilter<ServiceTokenFilter>();
    }
}
