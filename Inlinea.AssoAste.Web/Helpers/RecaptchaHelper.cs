namespace Inlinea.AssoAste.Helpers;

/// <summary>Come RecaptchaHelper del legacy: azioni reCAPTCHA disattivate, lette sia dai controller sia dalle viste.</summary>
public static class RecaptchaHelper
{
    static readonly HashSet<string> AzioniDisattivate = new(StringComparer.OrdinalIgnoreCase) { "richiesta_vendita", "acquisto_prodotti" };

    public static bool IsActionEnabled(string? action) => !AzioniDisattivate.Contains(action ?? "");
}
