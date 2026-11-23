using Inlinea.AssoAste.Services;

namespace Inlinea.AssoAste.Code;

/// <summary>
/// Le quattro caselle dei moduli legacy (privacy, newsletter, società del gruppo, termini) applicate ai TipoConsenso del DB,
/// con le stesse regole di SaveUserPrivacy/LoadPrivacyConsents del vecchio AccountController.
/// </summary>
public static class ConsensiLegacy
{
    /// <summary>Id fisso (uguale in tutti gli ambienti) di "Termini e condizioni di servizio" in TipoConsenso.</summary>
    public const int TerminiServizio = 16;

    enum Casella { Privacy, Newsletter, SocietaGruppo, Termini }

    static Casella Di(ConsensoSito t) =>
        t.Id == TerminiServizio ? Casella.Termini : t.Obbligatorio ? Casella.Privacy : t.Newsletter ? Casella.Newsletter : Casella.SocietaGruppo;

    public static Dictionary<int, bool> Valori(IEnumerable<ConsensoSito> tipi, bool privacy, bool newsletter, bool societaGruppo, bool termini) =>
        tipi.ToDictionary(t => t.Id, t => Di(t) switch
        {
            Casella.Termini => termini,
            Casella.Privacy => privacy,
            Casella.Newsletter => newsletter,
            _ => societaGruppo,
        });

    public static (bool Privacy, bool Newsletter, bool SocietaGruppo, bool Termini) Caselle(IEnumerable<ConsensoSito> consensi)
    {
        var attive = consensi.Where(c => c.Attivo).Select(Di).ToHashSet();
        return (attive.Contains(Casella.Privacy), attive.Contains(Casella.Newsletter), attive.Contains(Casella.SocietaGruppo), attive.Contains(Casella.Termini));
    }
}
