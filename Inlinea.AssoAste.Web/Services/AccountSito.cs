using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Services;

// Stessa forma dei record del Backend (Features/AccountSito), ridichiarati qui: il sito non referenzia il Backend.
public record UtenteSito(int Id, string? Nome, string? Cognome, string Email, Guid Stamp);
public record ConsensoSito(int Id, string Descrizione, bool Obbligatorio, bool Newsletter, bool Attivo);
public record ProfiloSito(int Id, string? Nome, string? Cognome, string Email, string? Telefono, string? CodiceFiscale, IReadOnlyList<ConsensoSito> Consensi, Guid Stamp, bool Attivo);
public record DatiRegistrazione(string Nome, string Cognome, string Email, string? Telefono, string? CodiceFiscale, string Password, IReadOnlyDictionary<int, bool> Consensi);
public record DatiProfilo(string Nome, string Cognome, string? Telefono, string? CodiceFiscale, IReadOnlyDictionary<int, bool> Consensi);

/// <summary>Dati rifiutati dal Backend (400): il messaggio è destinato al cliente.</summary>
public class AccountNonValidoException(string message) : Exception(message);

/// <summary>Account degli utenti del sito, via Backend (/api/sito/account). Guasti di rete/config: BackendSitoException.</summary>
public interface IAccountSito
{
    Task<UtenteSito?> Login(string email, string password, CancellationToken ct);
    Task RichiediMagicLink(string email, CancellationToken ct);
    Task Registra(DatiRegistrazione d, CancellationToken ct);
    Task RichiediReset(string email, CancellationToken ct);
    Task<UtenteSito?> ConsumaToken(string token, string scopo, string? nuovaPassword, CancellationToken ct);
    Task<ProfiloSito?> Profilo(int id, CancellationToken ct);
    Task AggiornaProfilo(int id, DatiProfilo d, CancellationToken ct);
    Task<bool> CambiaPassword(int id, string attuale, string nuova, CancellationToken ct);
    Task<IReadOnlyList<ConsensoSito>> Consensi(CancellationToken ct);
}

public class AccountSito : IAccountSito
{
    readonly HttpClient _http;

    public AccountSito(HttpClient http, IOptions<BackendOptions> opzioni)
    {
        _http = http;
        if (_http.BaseAddress is null && !string.IsNullOrWhiteSpace(opzioni.Value.BaseUrl)) _http.BaseAddress = new Uri(opzioni.Value.BaseUrl);
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", opzioni.Value.Token);
    }

    public Task<UtenteSito?> Login(string email, string password, CancellationToken ct) => BackendSito.Esegui("login", async () =>
    {
        using var r = await _http.PostAsJsonAsync("sito/account/login", new { email, password }, ct);
        if (r.StatusCode == HttpStatusCode.Unauthorized) return null;
        BackendSito.Verifica(r, "login");
        return await r.Content.ReadFromJsonAsync<UtenteSito>(ct);
    }, ct);

    public Task RichiediMagicLink(string email, CancellationToken ct) => Invia("magic-link", "richiesta magic link", new { email }, ct);

    public Task Registra(DatiRegistrazione d, CancellationToken ct) => Invia("registrazione", "registrazione", d, ct);

    public Task RichiediReset(string email, CancellationToken ct) => Invia("recupero-password", "recupero password", new { email }, ct);

    public Task<UtenteSito?> ConsumaToken(string token, string scopo, string? nuovaPassword, CancellationToken ct) => BackendSito.Esegui("consumo token", async () =>
    {
        using var r = await _http.PostAsJsonAsync("sito/account/token/consuma", new { token, scopo, nuovaPassword }, ct);
        if (r.StatusCode == HttpStatusCode.BadRequest) return null;
        BackendSito.Verifica(r, "consumo token");
        return await r.Content.ReadFromJsonAsync<UtenteSito>(ct);
    }, ct);

    public Task<ProfiloSito?> Profilo(int id, CancellationToken ct) => BackendSito.Esegui("lettura profilo", async () =>
    {
        using var r = await _http.GetAsync($"sito/account/utenti/{id}", ct);
        if (r.StatusCode == HttpStatusCode.NotFound) return null;
        BackendSito.Verifica(r, "lettura profilo");
        return await r.Content.ReadFromJsonAsync<ProfiloSito>(ct);
    }, ct);

    public Task AggiornaProfilo(int id, DatiProfilo d, CancellationToken ct) => BackendSito.Esegui("aggiornamento profilo", async () =>
    {
        using var r = await _http.PutAsJsonAsync($"sito/account/utenti/{id}", d, ct);
        await ControllaDati(r, "aggiornamento profilo", ct);
        return true;
    }, ct);

    public Task<bool> CambiaPassword(int id, string attuale, string nuova, CancellationToken ct) => BackendSito.Esegui("cambio password", async () =>
    {
        using var r = await _http.PostAsJsonAsync($"sito/account/utenti/{id}/password", new { attuale, nuova }, ct);
        if (r.StatusCode == HttpStatusCode.BadRequest) return false;
        BackendSito.Verifica(r, "cambio password");
        return true;
    }, ct);

    public Task<IReadOnlyList<ConsensoSito>> Consensi(CancellationToken ct) => BackendSito.Esegui("lettura consensi", async () =>
    {
        using var r = await _http.GetAsync("sito/account/consensi", ct);
        BackendSito.Verifica(r, "lettura consensi");
        return (IReadOnlyList<ConsensoSito>)(await r.Content.ReadFromJsonAsync<List<ConsensoSito>>(ct) ?? []);
    }, ct);

    Task Invia(string percorso, string operazione, object corpo, CancellationToken ct) => BackendSito.Esegui(operazione, async () =>
    {
        using var r = await _http.PostAsJsonAsync("sito/account/" + percorso, corpo, ct);
        await ControllaDati(r, operazione, ct);
        return true;
    }, ct);

    /// <summary>400 -> AccountNonValidoException col messaggio del Backend; altri errori -> BackendSitoException.</summary>
    static async Task ControllaDati(HttpResponseMessage r, string operazione, CancellationToken ct)
    {
        if (r.StatusCode == HttpStatusCode.BadRequest)
        {
            Errore? e = null;
            try { e = await r.Content.ReadFromJsonAsync<Errore>(ct); }
            catch (System.Text.Json.JsonException) { } // corpo vuoto o non JSON: messaggio di ripiego
            throw new AccountNonValidoException(string.IsNullOrWhiteSpace(e?.Message) ? "Dati non validi." : e.Message);
        }
        BackendSito.Verifica(r, operazione);
    }

    sealed record Errore(string? Message);
}
