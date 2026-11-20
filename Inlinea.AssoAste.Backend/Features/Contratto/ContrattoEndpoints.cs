using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Security;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

/// <param name="Corpo">Testo modificato solo per questa richiesta (null = modello).</param>
public record InvioContrattoRequest(MetodoPagamento? Metodo, string? Corpo = null);
public record SegnaPagatoRequest(string? Motivo);
public record TestoContrattoRequest(string? Corpo);
public record AnteprimaContrattoRequest(string? Corpo, Guid? IncidentId);

public static class ContrattoEndpoints
{
    /// <summary>Firma simulata: attiva per configurazione (Contratto:FirmaSimulata), di default ovunque tranne in produzione.</summary>
    public static bool FirmaSimulataAttiva(IConfiguration cfg, IHostEnvironment env) =>
        cfg.GetValue<bool?>("Contratto:FirmaSimulata") ?? !env.IsProduction();

    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/incidenti/{id:guid}").RequireAuthorization(Permessi.RichiesteGestisci);

        g.MapGet("/contratto/anteprima", (Guid id, ContrattoService s, CancellationToken ct) => Pdf(s, id, null, ct));
        g.MapPost("/contratto/anteprima", (Guid id, TestoContrattoRequest r, ContrattoService s, CancellationToken ct) => Pdf(s, id, r.Corpo, ct));
        // Testo del modello da cui partire per modificarlo solo per questa richiesta.
        g.MapGet("/contratto/testo", (ContrattoService s, CancellationToken ct) => s.Testo(ct));

        g.MapPost("/contratto/invia", (Guid id, InvioContrattoRequest r, ClaimsPrincipal u, HttpRequest http, ContrattoService s, CancellationToken ct) =>
            Esegui(async () =>
            {
                if (r.Metodo is not { } metodo) throw new ContrattoNonValidoException("Scegliere il metodo di pagamento.");
                await s.Invia(id, metodo, r.Corpo, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), $"{http.Scheme}://{http.Host}{http.PathBase}", ct);
            }));

        var m = app.MapGroup("/api/modello-contratto").RequireAuthorization(Permessi.ModelliEmailGestisci);
        m.MapGet("/", (ContrattoService s, CancellationToken ct) => s.Testo(ct));
        m.MapPut("/", (TestoContrattoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.Salva(r.Corpo, u.Identity?.Name, ct)));
        m.MapPost("/ripristina", (ContrattoService s, CancellationToken ct) => Esegui(() => s.Ripristina(ct)));
        m.MapPost("/anteprima", (AnteprimaContrattoRequest r, ContrattoService s, CancellationToken ct) => Pdf(s, r.IncidentId, r.Corpo, ct));

        g.MapPost("/pagamento/segna-pagato", (Guid id, SegnaPagatoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.SegnaPagato(id, r.Motivo ?? "", u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));

        // Contabile del bonifico: caricata dallo staff (es. arrivata per email), poi confermata o respinta.
        g.MapPost("/pagamento/contabile", (Guid id, IFormFile file, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(async () =>
            {
                await using var stream = file.OpenReadStream();
                await s.CaricaContabile(id, file.FileName, stream, file.Length, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct);
            })).DisableAntiforgery();
        g.MapPost("/pagamento/conferma-contabile", (Guid id, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.ConfermaContabile(id, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));
        g.MapPost("/pagamento/respingi-contabile", (Guid id, SegnaPagatoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.RespingiContabile(id, r.Motivo ?? "", u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));

        // Per il sito (token di servizio, risorsa "incident"): il cliente carica la contabile dall'area riservata.
        // shortcut: il sito deve verificare che la pratica sia del cliente collegato (il legacy non lo fa); da sistemare al passaggio del sito.
        app.MapPost("/api/incident/{id:guid}/contabile", (Guid id, IFormFile file, ContrattoService s, CancellationToken ct) =>
            Esegui(async () =>
            {
                await using var stream = file.OpenReadStream();
                await s.CaricaContabile(id, file.FileName, stream, file.Length, null, null, ct);
            }))
            .RequireAuthorization(ServiceTokenFilter.PolicySoloServizio).WithMetadata(new ServiceResource("incident"))
            .AddEndpointFilter<ServiceTokenFilter>().DisableAntiforgery();

        if (!FirmaSimulataAttiva(app.Configuration, app.Environment)) return;
        // Pubblica come lo sarà il webhook DocuSign: il token firmato dal Backend è l'unica protezione, per questo è spenta in produzione.
        app.MapGet("/firma-simulata/{token}", async (string token, ContrattoService s, CancellationToken ct) =>
            Pagina(await s.Firma(token, ct) switch
            {
                EsitoFirma.Firmato => ("Contratto firmato", "Grazie: la firma del contratto è stata registrata. Può chiudere questa pagina."),
                EsitoFirma.GiaFirmato => ("Contratto già firmato", "Il contratto risulta già firmato. Può chiudere questa pagina."),
                EsitoFirma.Superato => ("Link sostituito", "Le abbiamo inviato una versione più recente del contratto: usi il link dell'ultima email ricevuta."),
                _ => ("Link non valido", "Il link di firma non è valido, è scaduto oppure il contratto è stato annullato."),
            })).AllowAnonymous();
    }

    static IResult Pagina((string Titolo, string Testo) p) => Results.Content(
        $"<!doctype html><html lang=\"it\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{p.Titolo}</title></head>" +
        $"<body style=\"font-family:system-ui,sans-serif;max-width:36rem;margin:4rem auto;padding:0 1rem;color:#222\">" +
        $"<p style=\"color:#b45309;font-size:.85rem\">AMBIENTE DI PROVA — firma simulata, nessun valore legale</p><h1>{p.Titolo}</h1><p>{p.Testo}</p></body></html>",
        "text/html; charset=utf-8");

    /// <summary>PDF del contratto: della richiesta indicata o, senza, con i dati di esempio.</summary>
    static async Task<IResult> Pdf(ContrattoService s, Guid? id, string? corpo, CancellationToken ct)
    {
        try
        {
            var i = id is { } x ? await s.Carica(x, ct) : null;
            var nome = i is null ? "Modulo Ordine (esempio).pdf" : ContrattoService.NomeFile(i);
            return Results.File(await s.Genera(i, corpo, ct), ContrattoService.MimePdf, nome);
        }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (ContrattoNonValidoException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict); }
    }

    static async Task<IResult> Esegui(Func<Task> azione)
    {
        try { await azione(); return Results.NoContent(); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (ContrattoNonValidoException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict); }
    }
}
