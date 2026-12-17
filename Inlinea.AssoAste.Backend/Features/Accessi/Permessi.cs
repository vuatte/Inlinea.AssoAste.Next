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
    public const string ModelliEmailGestisci = "email.modelli.gestisci";
    public const string ProdottiGestisci = "prodotti.gestisci";
    public const string ClientiVisualizza = "clienti.visualizza";
    public const string ClientiModifica = "clienti.modifica";
    public const string ImpostazioniGestisci = "impostazioni.gestisci";
    public const string NotificheDestinatariGestisci = "notifiche.destinatari.gestisci";

    public static IReadOnlyList<string> Tutti { get; } =
        [RicercheVisualizza, RicercheSimula, RichiesteVisualizza, RichiesteGestisci, AccessiGestisci, AccessiImpersona, ModelliEmailGestisci, ProdottiGestisci,
         ClientiVisualizza, ClientiModifica, ImpostazioniGestisci, NotificheDestinatariGestisci];

    /// <summary>Permessi del ruolo User: tutti tranne gestione accessi, "Visualizza come", modelli email e catalogo prodotti.</summary>
    public static IReadOnlyList<string> PerUtente { get; } =
        Tutti.Where(p => p is not (AccessiGestisci or AccessiImpersona or ModelliEmailGestisci or ProdottiGestisci or ImpostazioniGestisci or NotificheDestinatariGestisci)).ToArray();
}
