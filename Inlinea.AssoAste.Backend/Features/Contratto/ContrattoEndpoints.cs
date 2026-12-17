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
    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/incidenti/{id:guid}").RequireAuthorization(Permessi.RichiesteGestisci);

        g.MapGet("/contratto/anteprima", (Guid id, ContrattoService s, CancellationToken ct) => Pdf(s, id, null, ct));
        g.MapPost("/contratto/anteprima", (Guid id, TestoContrattoRequest r, ContrattoService s, CancellationToken ct) => Pdf(s, id, r.Corpo, ct));
        // Testo del modello da cui partire per modificarlo solo per questa richiesta (campi con i valori reali).
        g.MapGet("/contratto/testo", async (Guid id, ContrattoService s, CancellationToken ct) =>
        {
            try { return Results.Ok(await s.TestoRichiesta(id, ct)); }
            catch (KeyNotFoundException) { return Results.NotFound(); }
        });

        g.MapPost("/contratto/invia", (Guid id, InvioContrattoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(async () =>
            {
                if (r.Metodo is not { } metodo) throw new ContrattoNonValidoException("Scegliere il metodo di pagamento.");
                await s.Invia(id, metodo, r.Corpo, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct);
            }));
        g.MapPost("/contratto/rimanda-email", (Guid id, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.RimandaEmailFirma(id, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));
        g.MapPost("/contratto/annulla", (Guid id, SegnaPagatoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.AnnullaBusta(id, r.Motivo ?? "", u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));

        // Prodotti e sconti della richiesta (ogni modifica va in timeline).
        g.MapPost("/righe", (Guid id, NuovaRigaRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.AggiungiRiga(id, r.ProdottoId, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));
        g.MapPut("/righe/{rigaId:guid}", (Guid id, Guid rigaId, RigaRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.ModificaRiga(id, rigaId, r.Prezzo, r.Sconto, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));
        g.MapDelete("/righe/{rigaId:guid}", (Guid id, Guid rigaId, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.RimuoviRiga(id, rigaId, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));
        g.MapPut("/sconto", (Guid id, ScontoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.ImpostaSconto(id, r.Sconto, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));

        var m = app.MapGroup("/api/modello-contratto").RequireAuthorization(Permessi.ModelliEmailGestisci);
        m.MapGet("/", (ContrattoService s, CancellationToken ct) => s.Testo(ct));
        m.MapPut("/", (TestoContrattoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.Salva(r.Corpo, u.Identity?.Name, ct)));
        m.MapPost("/ripristina", (ContrattoService s, CancellationToken ct) => Esegui(() => s.Ripristina(ct)));
        m.MapPost("/anteprima", (AnteprimaContrattoRequest r, ContrattoService s, CancellationToken ct) => Pdf(s, r.IncidentId, r.Corpo, ct));

        g.MapPost("/pagamento/segna-pagato", (Guid id, SegnaPagatoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(() => s.SegnaPagato(id, r.Motivo ?? "", u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct)));
        // Link Stripe al cliente (anche per passare da bonifico a carta); l'URL torna allo staff da copiare.
        g.MapPost("/pagamento/link", (Guid id, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(async () => Results.Ok(new { url = await s.InviaLinkPagamento(id, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct) })));
        g.MapPost("/pagamento/metodo", (Guid id, InvioContrattoRequest r, ClaimsPrincipal u, ContrattoService s, CancellationToken ct) =>
            Esegui(async () =>
            {
                if (r.Metodo is not { } metodo) throw new ContrattoNonValidoException("Scegliere il metodo di pagamento.");
                await s.CambiaMetodoPagamento(id, metodo, u.Identity?.Name ?? "staff", AssegnazioneService.AccountStaff(u), ct);
            }));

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
    }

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

    static Task<IResult> Esegui(Func<Task> azione) => Esegui(async () => { await azione(); return Results.NoContent(); });

    static async Task<IResult> Esegui(Func<Task<IResult>> azione)
    {
        try { return await azione(); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (ContrattoNonValidoException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict); }
    }
}
