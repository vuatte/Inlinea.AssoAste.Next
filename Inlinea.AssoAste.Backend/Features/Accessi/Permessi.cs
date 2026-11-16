namespace Inlinea.AssoAste.Backend.Features.Accessi;

/// <summary>Catalogo dei permessi applicativi (fisso nel codice, assegnato ai ruoli nel DB).</summary>
public static class Permessi
{
    public const string RicercheVisualizza = "ricerche.visualizza";
    public const string RicercheSimula = "ricerche.simula";
    public const string RichiesteVisualizza = "richieste.visualizza";
    public const string RichiesteGestisci = "richieste.gestisci";
    public const string AccessiGestisci = "accessi.gestisci";

    public const string AccessiImpersona = "accessi.impersona";

    public static IReadOnlyList<string> Tutti { get; } =
        [RicercheVisualizza, RicercheSimula, RichiesteVisualizza, RichiesteGestisci, AccessiGestisci, AccessiImpersona];

    /// <summary>Permessi del ruolo User: tutti tranne gestione accessi e "Visualizza come".</summary>
    public static IReadOnlyList<string> PerUtente { get; } = Tutti.Where(p => p is not (AccessiGestisci or AccessiImpersona)).ToArray();
}
