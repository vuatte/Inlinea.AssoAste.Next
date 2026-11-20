namespace Inlinea.AssoAste.Backend.Features.AccountSito;

/// <summary>Sezione "Sito". UrlBase (es. https://www.assoaste.it) e' l'unica origine dei link nelle email: mai l'host della richiesta.</summary>
public class AccountSitoOptions
{
    public string UrlBase { get; set; } = "";

    public static bool UrlValido(string? u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && x.Scheme == Uri.UriSchemeHttps;

    public string Link(string percorso, string token) => $"{UrlBase.TrimEnd('/')}/Account/{percorso}?token={token}";
}
