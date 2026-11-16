using System.Text.Json;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate;

// Simulazione: esegue su OpenCluster la ricerca salvata (tabella legacy, sola lettura) e restituisce la prima pagina.
public static class SimulaEndpoint
{
    public static async Task<IResult> SimulaAsync(int idRicerca, string? utente, AssoAsteDbContext db, IOpenClusterClient client, TimeProvider clock, CancellationToken ct)
    {
        var ricerca = await db.RicercheLegacy.AsNoTracking().FirstOrDefaultAsync(r => r.IdRicercaSalvata == idRicerca, ct);
        var json = ricerca?.JsonParameters;
        if (ricerca is null)
        {
            Log.Information("Simulazione ricerca {IdRicerca} da {Utente}: 404", idRicerca, utente);
            return Results.NotFound(new { message = "Ricerca non trovata" });
        }

        SearchRequest? req = null;
        if (!string.IsNullOrWhiteSpace(json))
        {
            try { req = JsonSerializer.Deserialize<PreferenzeParametri>(json, OpcJson.Opzioni) is { } p ? RicercaMapper.Mappa(p, DateOnly.FromDateTime(clock.GetLocalNow().DateTime)) : null; }
            catch (JsonException) { /* req resta null -> 422 */ }
        }
        if (req is null)
        {
            Log.Information("Simulazione ricerca {IdRicerca} da {Utente}: 422", idRicerca, utente);
            return Results.UnprocessableEntity(new { message = "Ricerca non simulabile: parametri non leggibili o genere mancante." });
        }

        try
        {
            var r = await client.CercaAsync(req, ct);
            Log.Information("Simulazione ricerca {IdRicerca} da {Utente}: ok ({Totale} risultati)", idRicerca, utente, r.Total);
            return Results.Ok(new { total = r.Total, rows = r.Rows });
        }
        catch (OpenClusterException e)
        {
            // Solo il tipo/messaggio generico dell'eccezione: mai credenziali ne' corpo della risposta.
            Log.Warning("Simulazione ricerca {IdRicerca} da {Utente}: 502 ({Motivo})", idRicerca, utente, e.Message);
            return Results.Json(new { message = "Servizio OpenCluster non disponibile, riprovare piu' tardi." }, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    public static void MapSimula(this IEndpointRouteBuilder app)
    {
        // Gruppo/endpoint separato dal gruppo .../utenti (RicercheVisualizza): qui serve solo RicercheSimula.
        app.MapPost("/api/ricerche-salvate/{idRicerca:int}/simula",
                (int idRicerca, HttpContext http, AssoAsteDbContext db, IOpenClusterClient client, TimeProvider clock, CancellationToken ct) =>
                    SimulaAsync(idRicerca, http.User.NomeAttore(), db, client, clock, ct))
            .RequireAuthorization(Permessi.RicercheSimula);
    }
}
