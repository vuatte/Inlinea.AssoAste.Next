using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Services;

/// <summary>Configurazione "Recaptcha" (SecretKey solo da user-secrets/variabili d'ambiente). MinScore predefinito 0.5 come il legacy.</summary>
public class RecaptchaOptions
{
    public string? SiteKey { get; set; }
    public string? SecretKey { get; set; }
    public double MinScore { get; set; } = 0.5;
}

public interface IRecaptcha
{
    /// <summary>true se la verifica v3 passa (successo, azione giusta, score sufficiente) oppure se reCAPTCHA non è configurato, come il legacy.</summary>
    Task<bool> Valido(string? token, string azione, string? ip, CancellationToken ct);
}

/// <summary>Verifica reCAPTCHA v3 su Google (come RecaptchaHelper.VerifyAsync/IsValidFor del legacy).</summary>
public class Recaptcha(HttpClient http, IOptions<RecaptchaOptions> opzioni, ILogger<Recaptcha> log) : IRecaptcha
{
    public async Task<bool> Valido(string? token, string azione, string? ip, CancellationToken ct)
    {
        var o = opzioni.Value;
        if (string.IsNullOrWhiteSpace(o.SiteKey) || string.IsNullOrWhiteSpace(o.SecretKey)) return true;
        if (string.IsNullOrWhiteSpace(token)) return false;
        try
        {
            var campi = new Dictionary<string, string> { ["secret"] = o.SecretKey, ["response"] = token };
            if (!string.IsNullOrEmpty(ip)) campi["remoteip"] = ip;
            using var r = await http.PostAsync("https://www.google.com/recaptcha/api/siteverify", new FormUrlEncodedContent(campi), ct);
            if (!r.IsSuccessStatusCode) return false;
            var e = await r.Content.ReadFromJsonAsync<Esito>(ct);
            var ok = e is { Success: true } && string.Equals(e.Action, azione, StringComparison.OrdinalIgnoreCase) && e.Score >= o.MinScore;
            if (!ok) log.LogInformation("reCAPTCHA non valido per {Azione}: score {Score}", azione, e?.Score.ToString(CultureInfo.InvariantCulture));
            return ok;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogWarning("Verifica reCAPTCHA non disponibile: {Motivo}", ex.Message);
            return false;
        }
    }

    sealed record Esito(bool Success, double Score, string? Action, [property: JsonPropertyName("error-codes")] string[]? ErrorCodes);
}
