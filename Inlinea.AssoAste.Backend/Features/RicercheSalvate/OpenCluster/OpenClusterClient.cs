using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate.OpenCluster;

// class (non record): il ToString() di un record stamperebbe la password.
public class OpenClusterOptions
{
    public string BaseUrl { get; init; } = "";
    public string User { get; init; } = "";
    public string Password { get; init; } = "";
}

/// <summary>Messaggio generico: mai password, token o corpo della risposta.</summary>
public class OpenClusterException(string message, Exception? inner = null) : Exception(message, inner);

public interface IOpenClusterClient
{
    Task<SearchResponse> CercaAsync(SearchRequest r, CancellationToken ct);
}

// Porting di OpenClusterAPI.LoginAsync / SearchAnnunciAsync (DAL): POST /auth/login -> accessToken, POST /searchannunci con Bearer.
public class OpenClusterClient(HttpClient http, IOptions<OpenClusterOptions> opzioni) : IOpenClusterClient
{
    record LoginResponse(string? AccessToken);

    public async Task<SearchResponse> CercaAsync(SearchRequest r, CancellationToken ct)
    {
        var o = opzioni.Value;
        if (string.IsNullOrWhiteSpace(o.BaseUrl) || string.IsNullOrWhiteSpace(o.User) || string.IsNullOrWhiteSpace(o.Password))
            throw new OpenClusterException("OpenCluster non configurato.");
        var baseUrl = o.BaseUrl.TrimEnd('/');
        try
        {
            // shortcut: login a ogni simulazione, cache del token se l'uso cresce
            using var login = await http.PostAsync(baseUrl + "/auth/login",
                Json(new { username = o.User, password = o.Password }), ct);
            if (!login.IsSuccessStatusCode) throw new OpenClusterException("Login a OpenCluster rifiutato.");
            var token = (await login.Content.ReadFromJsonAsync<LoginResponse>(OpcJson.Opzioni, ct))?.AccessToken;
            if (string.IsNullOrEmpty(token)) throw new OpenClusterException("Login a OpenCluster senza token.");

            using var req = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/searchannunci") { Content = Json(r) };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) throw new OpenClusterException($"Ricerca su OpenCluster fallita (HTTP {(int)res.StatusCode}).");
            var sr = await res.Content.ReadFromJsonAsync<SearchResponse>(OpcJson.Opzioni, ct)
                ?? throw new OpenClusterException("Risposta vuota da OpenCluster.");
            return sr.Rows is null ? sr with { Rows = [] } : sr;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (OpenClusterException) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException)
        {
            // Timeout (TaskCanceledException senza token del chiamante) incluso; il messaggio dell'eccezione interna non viene propagato.
            throw new OpenClusterException("OpenCluster non raggiungibile o risposta non valida.", e);
        }
    }

    static StringContent Json<T>(T v) => new(JsonSerializer.Serialize(v, OpcJson.Opzioni), Encoding.UTF8, "application/json");
}
