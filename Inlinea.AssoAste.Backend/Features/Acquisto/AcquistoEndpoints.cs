using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Security;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Acquisto;

/// <summary>POST /api/acquisto: il sito crea la richiesta in un colpo solo; le email partono dopo il salvataggio.</summary>
public static class AcquistoEndpoints
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/api/acquisto", CreaAsync)
            .RequireAuthorization(ServiceTokenFilter.PolicySoloServizio)
            .WithMetadata(new ServiceResource("acquisto")).AddEndpointFilter<ServiceTokenFilter>();

    public static async Task<IResult> CreaAsync(AcquistoRequest r, AcquistoService s, AssoAsteDbContext db, EmailService email, IConfiguration cfg, CancellationToken ct)
    {
        AcquistoCreato creato;
        try { creato = await s.Crea(r, ct); }
        catch (AcquistoNonValidoException e) { return Results.BadRequest(new { message = e.Message }); }

        await InviaSicuro(db, email, "acquisto-conferma", creato.IncidentId, [], ct);
        // Senza destinatari configurati la notifica non parte: mai verso gli indirizzi d'esempio del catalogo.
        if (cfg["Acquisto:DestinatariStaff"] is { Length: > 0 } staff)
        {
            var link = cfg["Acquisto:UrlBackOffice"] is { Length: > 0 } bo ? $"{bo.TrimEnd('/')}/#/richieste/{creato.IncidentId}" : "";
            await InviaSicuro(db, email, "acquisto-notifica-staff", creato.IncidentId,
                new() { ["Staff.Destinatari"] = staff, ["Link.SchedaRichiesta"] = link }, ct);
        }
        else Log.Warning("Acquisto {Ticket}: Acquisto:DestinatariStaff non configurato, notifica allo staff non inviata", creato.Ticket);

        return Results.Created($"/api/incident/{creato.IncidentId}", creato);
    }

    /// <summary>La richiesta è già salvata: un errore d'invio si registra (EmailService lo scrive in timeline) ma non annulla l'acquisto.</summary>
    internal static async Task InviaSicuro(AssoAsteDbContext db, EmailService email, string codice, Guid incidentId, Dictionary<string, string?> extra, CancellationToken ct)
    {
        try
        {
            var c = await ValoriDaRichiesta.Carica(db, incidentId, CatalogoEmail.Esempio(CatalogoEmail.Trova(codice)!), ct)
                ?? throw new InvalidOperationException($"Richiesta {incidentId} non trovata");
            var valori = new Dictionary<string, string?>(c.Valori);
            foreach (var (k, v) in extra) valori[k] = v;
            await email.Invia(codice, c with { Valori = valori }, ct);
        }
        catch (Exception e)
        {
            Log.Error(e, "Acquisto: invio {Codice} per la richiesta {Id} non riuscito", codice, incidentId);
        }
    }
}
