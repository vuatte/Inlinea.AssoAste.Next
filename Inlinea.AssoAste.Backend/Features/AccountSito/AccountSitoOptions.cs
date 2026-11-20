namespace Inlinea.AssoAste.Backend.Features.AccountSito;

/// <summary>Sezione "Sito". UrlBase (es. https://www.assoaste.it) e' l'unica origine dei link nelle email: mai l'host della richiesta.</summary>
public class AccountSitoOptions
{
    public string UrlBase { get; set; } = "";
}
