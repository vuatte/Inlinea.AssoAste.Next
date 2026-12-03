using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Inlinea.AssoAste.Backend.Features.Pagamento;

/// <summary>Sezione "Stripe". Chiavi solo in user-secrets / variabili d'ambiente, mai nel repo.</summary>
public class StripeOptions
{
    public string SecretKey { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    /// <summary>Base pubblica del link di pagamento, es. https://backend/paga.</summary>
    public string UrlPagamento { get; set; } = "";
}

public record SessioneDaCreare(long ImportoCentesimi, string Descrizione, string Ticket, Guid IncidentId, string? Email, string SuccessUrl, string CancelUrl);

public record SessioneCreata(string Id, string Url);

public interface IStripe
{
    Task<SessioneCreata> CreaSessione(SessioneDaCreare s, CancellationToken ct);
    /// <summary>Fa scadere la sessione; se e' gia' scaduta o completata non e' un errore.</summary>
    Task ScadiSessione(string sessionId, CancellationToken ct);
}

public class StripeException(string messaggio, Exception? interna = null) : Exception(messaggio, interna);

/// <summary>Verifica dell'intestazione Stripe-Signature (t=...,v1=...).</summary>
public static class StripeFirma
{
    const int ToleranzaSecondi = 300;

    public static bool Valida(ReadOnlySpan<byte> corpo, string? intestazione, string? segreto, DateTimeOffset adesso)
    {
        if (string.IsNullOrEmpty(intestazione) || string.IsNullOrEmpty(segreto)) return false;

        long? t = null;
        var firme = new List<byte[]>();
        foreach (var parte in intestazione.Split(','))
        {
            var kv = parte.Split('=', 2);
            if (kv.Length != 2) continue;
            var chiave = kv[0].Trim();
            if (chiave == "t" && long.TryParse(kv[1], NumberStyles.None, CultureInfo.InvariantCulture, out var v)) t = v;
            else if (chiave == "v1" && kv[1].Length == 64 && IsHex(kv[1])) firme.Add(Convert.FromHexString(kv[1]));
        }
        if (t is not { } ts || firme.Count == 0) return false;
        if (Math.Abs(adesso.ToUnixTimeSeconds() - ts) > ToleranzaSecondi) return false;

        var prefisso = Encoding.UTF8.GetBytes($"{ts.ToString(CultureInfo.InvariantCulture)}.");
        var payload = new byte[prefisso.Length + corpo.Length];
        prefisso.CopyTo(payload, 0);
        corpo.CopyTo(payload.AsSpan(prefisso.Length));
        var atteso = HMACSHA256.HashData(Encoding.UTF8.GetBytes(segreto), payload);

        var ok = false;
        foreach (var f in firme) ok |= CryptographicOperations.FixedTimeEquals(f, atteso);
        return ok;
    }

    static bool IsHex(string s) => s.All(Uri.IsHexDigit);
}
