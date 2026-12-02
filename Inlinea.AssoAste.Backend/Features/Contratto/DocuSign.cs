using System.Security.Cryptography;
using System.Text;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

/// <summary>Sezione "DocuSign" della configurazione. PrivateKey e HmacKey sono segreti (user-secrets).</summary>
public class DocuSignOptions
{
    /// <summary>Host del server OAuth, senza schema (es. account-d.docusign.com); e' anche l'audience del JWT.</summary>
    public string AuthServer { get; set; } = "";
    public string IntegrationKey { get; set; } = "";
    public string UserId { get; set; } = "";
    public string AccountId { get; set; } = "";
    public string Scope { get; set; } = "signature impersonation";
    public string PrivateKey { get; set; } = "";
    public string StripeGatewayId { get; set; } = "";
    public string HmacKey { get; set; } = "";
    public string UrlWebhook { get; set; } = "";
}

public record FirmatarioBusta(Guid ContattoId, string Nome, string Email);

/// <summary>Importo null = niente pagamento in busta (Bonifico). EmailDaDocuSign false = la mail al cliente la manda AssoAste.</summary>
public record BustaDaInviare(string NomeDocumento, byte[] Pdf, FirmatarioBusta Firmatario, decimal? Importo, string Ticket, string Oggetto, string Testo, bool EmailDaDocuSign);

/// <summary>Messaggio leggibile dallo staff, mai segreti.</summary>
public class DocuSignException(string message) : Exception(message);

/// <summary>Busta inesistente, gia' annullata o gia' chiusa.</summary>
public class BustaNonAnnullabileException(string message) : DocuSignException(message);

public interface IDocuSign
{
    Task<string> CreaBusta(BustaDaInviare b, CancellationToken ct);
    Task RimandaEmail(string envelopeId, CancellationToken ct);
    Task Annulla(string envelopeId, string motivo, CancellationToken ct);
    Task<string> UrlFirma(string envelopeId, FirmatarioBusta f, string returnUrl, CancellationToken ct);
    Task<byte[]> ScaricaFirmato(string envelopeId, CancellationToken ct);
}

public static class DocuSignHmac
{
    /// <summary>True se una delle firme (X-DocuSign-Signature-N) e' Base64(HMACSHA256(corpo, chiave)). Chiave vuota = false.</summary>
    public static bool Valida(ReadOnlySpan<byte> corpo, IEnumerable<string> firme, string chiave)
    {
        if (string.IsNullOrEmpty(chiave)) return false;
        var atteso = HMACSHA256.HashData(Encoding.UTF8.GetBytes(chiave), corpo);
        foreach (var f in firme)
        {
            try { if (CryptographicOperations.FixedTimeEquals(atteso, Convert.FromBase64String(f))) return true; }
            catch (FormatException) { }
        }
        return false;
    }
}
