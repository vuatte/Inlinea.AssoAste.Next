using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Inlinea.AssoAste.Import;

/// <summary>Sorgente dei dati CRM: solo lettura.</summary>
public interface IFonteCrm
{
    IAsyncEnumerable<JsonElement> Leggi(string entitySet, string query, CancellationToken ct);
}

/// <summary>Client Dataverse Web API in SOLA LETTURA: espone solo GET, mai POST/PATCH/DELETE.</summary>
public class CrmClient(HttpClient http, Func<CancellationToken, Task<string>> token) : IFonteCrm
{
    public async IAsyncEnumerable<JsonElement> Leggi(string entitySet, string query, [EnumeratorCancellation] CancellationToken ct)
    {
        string? url = $"api/data/v9.2/{entitySet}?{query}";
        while (url != null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await token(ct));
            req.Headers.Add("Prefer", "odata.maxpagesize=500, odata.include-annotations=\"OData.Community.Display.V1.FormattedValue,Microsoft.Dynamics.CRM.lookuplogicalname\"");
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var resp = await http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException($"CRM: GET {entitySet} ha risposto {(int)resp.StatusCode} {await resp.Content.ReadAsStringAsync(ct)}");
            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            foreach (var e in doc.RootElement.GetProperty("value").EnumerateArray()) yield return e.Clone();
            url = doc.RootElement.TryGetProperty("@odata.nextLink", out var next) ? next.GetString() : null;
        }
    }

    /// <summary>Token client credentials (app Entra già usata dalla vecchia WebAPI), in cache fino a 5 minuti dalla scadenza.</summary>
    public static Func<CancellationToken, Task<string>> TokenClientCredentials(HttpClient http, string tenantId, string clientId, string clientSecret, Uri crm)
    {
        string? valore = null;
        var scade = DateTime.MinValue;
        return async ct =>
        {
            if (valore != null && scade > DateTime.UtcNow.AddMinutes(5)) return valore;
            using var resp = await http.PostAsync($"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["scope"] = $"{crm.GetLeftPart(UriPartial.Authority)}/.default",
            }), ct);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (!resp.IsSuccessStatusCode || !doc.RootElement.TryGetProperty("access_token", out var at))
                throw new InvalidOperationException($"Autenticazione al CRM fallita ({(int)resp.StatusCode}): " +
                    (doc.RootElement.TryGetProperty("error_description", out var d) ? d.GetString() : "nessun dettaglio"));
            valore = at.GetString()!;
            scade = DateTime.UtcNow.AddSeconds(doc.RootElement.GetProperty("expires_in").GetInt32());
            return valore;
        };
    }
}
