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

    public const string ClientAstegiudiziarie = "astegiudiziarie";

    /// <summary>
    /// Risposta di Search/GetUrlFromIdEsperimentoVenditaPVP come la legge il sito (SearchController.GetUrlAnnuncio):
    /// stringa JSON, percorso/URL nudo o oggetto con "url"; il percorso diventa https://astegiudiziarie.it/...
    /// </summary>
    public static string? UrlDaRisposta(string? contenuto)
    {
        var c = contenuto?.Trim();
        if (string.IsNullOrEmpty(c)) return null;
        string? percorso = null;
        try
        {
            if (c.StartsWith('"')) percorso = JsonSerializer.Deserialize<string>(c);
            else if (c.StartsWith('/') || c.StartsWith("http", StringComparison.OrdinalIgnoreCase)) percorso = c;
            else if (c.StartsWith('{'))
                using (var doc = JsonDocument.Parse(c))
                    percorso = doc.RootElement.EnumerateObject().FirstOrDefault(p => p.Name.Equals("url", StringComparison.OrdinalIgnoreCase)).Value is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
        }
        catch (JsonException) { return null; }
        if (string.IsNullOrWhiteSpace(percorso)) return null;
        // Solo pagine di astegiudiziarie.it: un URL assoluto altrove non viene riproposto al browser.
        if (percorso.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return Uri.TryCreate(percorso, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
                && (u.Host == "astegiudiziarie.it" || u.Host.EndsWith(".astegiudiziarie.it")) ? u.ToString() : null;
        return "https://astegiudiziarie.it" + (percorso.StartsWith('/') ? percorso : "/" + percorso);
    }

    public static void MapSimula(this IEndpointRouteBuilder app)
    {
        // Pagina pubblica dell'annuncio su astegiudiziarie.it (come il pulsante dei risultati sul sito). Null = il Client usa il link di OpenCluster.
        app.MapGet("/api/ricerche-salvate/url-annuncio", async (string? id, [Microsoft.AspNetCore.Mvc.FromServices] IHttpClientFactory http, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(id)) return Results.Ok(new { url = (string?)null });
            try
            {
                using var r = await http.CreateClient(ClientAstegiudiziarie)
                    .GetAsync("Search/GetUrlFromIdEsperimentoVenditaPVP?idEsperimentoVenditaPVP=" + Uri.EscapeDataString(id), ct);
                return Results.Ok(new { url = r.IsSuccessStatusCode ? UrlDaRisposta(await r.Content.ReadAsStringAsync(ct)) : null });
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                Log.Warning("Url annuncio {Id} da astegiudiziarie non disponibile: {Motivo}", id, e.Message);
                return Results.Ok(new { url = (string?)null });
            }
        }).RequireAuthorization(Permessi.RicercheSimula);

        // Gruppo/endpoint separato dal gruppo .../utenti (RicercheVisualizza): qui serve solo RicercheSimula.
        app.MapPost("/api/ricerche-salvate/{idRicerca:int}/simula",
                (int idRicerca, HttpContext http, AssoAsteDbContext db, IOpenClusterClient client, TimeProvider clock, CancellationToken ct) =>
                    SimulaAsync(idRicerca, http.User.NomeAttore(), db, client, clock, ct))
            .RequireAuthorization(Permessi.RicercheSimula);
    }
}
