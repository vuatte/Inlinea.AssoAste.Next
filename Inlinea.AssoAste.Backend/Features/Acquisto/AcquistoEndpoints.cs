using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Notifiche;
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
        // Una email per gruppo di destinatari, con i soli pacchetti di sua competenza; mai verso gli indirizzi d'esempio del catalogo.
        try
        {
            var sm = await SmistamentoStaff.Calcola(db, creato.IncidentId, ct);
            var link = SmistamentoStaff.LinkScheda(cfg, creato.IncidentId);
            foreach (var g in sm.Gruppi)
                await InviaSicuro(db, email, "acquisto-notifica-staff", creato.IncidentId,
                    new() { ["Staff.Destinatari"] = string.Join(";", g.Indirizzi), ["Link.SchedaRichiesta"] = link }, ct,
                    g.Righe.Select(r => new RigaElenco(r.Nome)).ToList());
            await SmistamentoStaff.SegnalaScoperte(db, creato.IncidentId, sm.Scoperte, ct);
            if (sm.Gruppi.Count == 0 && sm.Scoperte.Count == 0) Log.Warning("Acquisto {Ticket}: nessun pacchetto da notificare allo staff", creato.Ticket);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Log.Error(e, "Acquisto {Ticket}: smistamento della notifica allo staff non riuscito", creato.Ticket);
        }

        return Results.Created($"/api/incident/{creato.IncidentId}", creato);
    }

    /// <summary>La richiesta è già salvata: un errore d'invio si registra (EmailService lo scrive in timeline) ma non annulla l'acquisto.</summary>
    internal static async Task InviaSicuro(AssoAsteDbContext db, EmailService email, string codice, Guid incidentId, Dictionary<string, string?> extra, CancellationToken ct, IReadOnlyList<RigaElenco>? pacchetti = null)
    {
        try
        {
            var c = await ValoriDaRichiesta.Carica(db, incidentId, CatalogoEmail.Esempio(CatalogoEmail.Trova(codice)!), ct)
                ?? throw new InvalidOperationException($"Richiesta {incidentId} non trovata");
            var valori = new Dictionary<string, string?>(c.Valori);
            foreach (var (k, v) in extra) valori[k] = v;
            var elenchi = pacchetti is null ? c.Elenchi : new Dictionary<string, IReadOnlyList<RigaElenco>>(c.Elenchi) { ["Elenco.Pacchetti"] = pacchetti };
            await email.Invia(codice, c with { Valori = valori, Elenchi = elenchi }, ct);
        }
        catch (Exception e)
        {
            Log.Error(e, "Acquisto: invio {Codice} per la richiesta {Id} non riuscito", codice, incidentId);
        }
    }
}
