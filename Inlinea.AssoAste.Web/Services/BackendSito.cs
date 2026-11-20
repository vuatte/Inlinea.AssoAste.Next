using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Services;

/// <summary>Configurazione "Backend": URL base (termina con /api/) e token di servizio (solo user-secrets/variabili d'ambiente).</summary>
public class BackendOptions
{
    public string BaseUrl { get; set; } = "";
    public string Token { get; set; } = "";
}

public record NuovoContatto(string Nome, string Cognome, string Email, string? Telefono);
public record NuovaRichiesta(Guid ContattoId, string Titolo, string Descrizione, int OrigineCaso, int TipoCaso);

/// <summary>Errore di una chiamata al Backend: il messaggio contiene solo l'operazione e lo status, mai corpo o token.</summary>
public class BackendSitoException(string message) : Exception(message);

/// <summary>Chiamate del sito al nuovo Backend (sostituisce ApiService del legacy, stesso contratto JSON del CRM).</summary>
public interface IBackendSito
{
    Task<Guid?> CercaContattoPerEmail(string email, CancellationToken ct);
    Task<Guid> CreaContatto(NuovoContatto c, CancellationToken ct);
    Task<Guid> CreaRichiesta(NuovaRichiesta r, CancellationToken ct);
    Task InviaEmail(string codice, IReadOnlyDictionary<string, string?> valori, Guid? incidentId, CancellationToken ct);
}

public class BackendSito : IBackendSito
{
    readonly HttpClient _http;

    public BackendSito(HttpClient http, IOptions<BackendOptions> opzioni)
    {
        _http = http;
        if (_http.BaseAddress is null && !string.IsNullOrWhiteSpace(opzioni.Value.BaseUrl)) _http.BaseAddress = new Uri(opzioni.Value.BaseUrl);
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", opzioni.Value.Token);
    }

    public Task<Guid?> CercaContattoPerEmail(string email, CancellationToken ct) => Esegui("ricerca contatto", async () =>
    {
        var filtro = $"emailaddress1 eq '{email.Replace("'", "''")}'";
        using var r = await _http.GetAsync("contact?filter=" + Uri.EscapeDataString(filtro), ct);
        Verifica(r, "ricerca contatto");
        var lista = await r.Content.ReadFromJsonAsync<List<IdContatto>>(ct);
        return lista is { Count: > 0 } ? lista[0].Id : null;
    }, ct);

    public Task<Guid> CreaContatto(NuovoContatto c, CancellationToken ct) => Esegui("creazione contatto", async () =>
    {
        var corpo = new JsonObject
        {
            ["firstname"] = c.Nome, ["lastname"] = c.Cognome, ["emailaddress1"] = c.Email, ["mobilephone"] = c.Telefono, ["customertypecode"] = 1,
        };
        using var r = await _http.PostAsJsonAsync("contact", corpo, ct);
        Verifica(r, "creazione contatto");
        return (await r.Content.ReadFromJsonAsync<IdContatto>(ct))?.Id ?? throw new BackendSitoException("Creazione contatto: id mancante nella risposta.");
    }, ct);

    public Task<Guid> CreaRichiesta(NuovaRichiesta n, CancellationToken ct) => Esegui("creazione richiesta", async () =>
    {
        var corpo = new JsonObject
        {
            ["title"] = n.Titolo, ["description"] = n.Descrizione, ["caseorigincode"] = n.OrigineCaso, ["casetypecode"] = n.TipoCaso,
            ["customerid_contact@odata.bind"] = $"/contacts({n.ContattoId})",
        };
        using var r = await _http.PostAsJsonAsync("incident", corpo, ct);
        Verifica(r, "creazione richiesta");
        return (await r.Content.ReadFromJsonAsync<IdRichiesta>(ct))?.Id ?? throw new BackendSitoException("Creazione richiesta: id mancante nella risposta.");
    }, ct);

    public Task InviaEmail(string codice, IReadOnlyDictionary<string, string?> valori, Guid? incidentId, CancellationToken ct) => Esegui("invio email", async () =>
    {
        using var r = await _http.PostAsJsonAsync("email/invia", new { codice, valori, incidentId }, ct);
        Verifica(r, "invio email");
        var esito = await r.Content.ReadFromJsonAsync<EsitoEmail>(ct);
        // Inviata=false: modello disattivato o destinatari mancanti (il Backend non lancia): per il sito è un invio non riuscito
        if (esito is not { Inviata: true }) throw new BackendSitoException($"Email \"{codice}\" non inviata: {esito?.Avviso}");
        return true;
    }, ct);

    /// <summary>
    /// Backend spento, lento, risposta non JSON o URL non configurato diventano BackendSitoException, così il form gestisce il guasto.
    /// Il messaggio non riporta quello originale: potrebbe contenere l'URL con l'email cercata.
    /// </summary>
    internal static async Task<T> Esegui<T>(string operazione, Func<Task<T>> chiamata, CancellationToken ct)
    {
        try { return await chiamata(); }
        catch (Exception e) when (e is HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or NotSupportedException
                                  || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new BackendSitoException($"Backend: {operazione} non riuscita ({e.GetType().Name}).");
        }
    }

    internal static void Verifica(HttpResponseMessage r, string operazione)
    {
        if (!r.IsSuccessStatusCode) throw new BackendSitoException($"Backend: {operazione} non riuscita ({(int)r.StatusCode}).");
    }

    sealed record IdContatto([property: JsonPropertyName("contactid")] Guid? Id);
    sealed record IdRichiesta([property: JsonPropertyName("incidentid")] Guid? Id);
    sealed record EsitoEmail(bool Inviata, string? Avviso);
}
