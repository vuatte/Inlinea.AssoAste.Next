using System.DirectoryServices.AccountManagement;
using System.Runtime.Versioning;

namespace Inlinea.AssoAste.Backend.Features.Accessi;

/// <summary>Ricava il nome da mostrare (nome e cognome) di un account di dominio.</summary>
public interface INomeResolver
{
    /// <summary>Nome visualizzato, oppure null se l'account non ne ha uno. Può lanciare se la directory non risponde.</summary>
    string? Risolvi(string account);
}

/// <summary>Legge il DisplayName da Active Directory (sola lettura). Solo Windows: il Backend gira su IIS in dominio.</summary>
[SupportedOSPlatform("windows")]
public class AdNomeResolver : INomeResolver
{
    public string? Risolvi(string account)
    {
        // Negotiate fornisce "DOMINIO\utente".
        var i = account.IndexOf('\\');
        var dominio = i > 0 ? account[..i] : null;
        var sam = i >= 0 ? account[(i + 1)..] : account;

        using var ctx = dominio is null ? new PrincipalContext(ContextType.Domain) : new PrincipalContext(ContextType.Domain, dominio);
        using var utente = UserPrincipal.FindByIdentity(ctx, IdentityType.SamAccountName, sam);
        return utente?.DisplayName;
    }
}
