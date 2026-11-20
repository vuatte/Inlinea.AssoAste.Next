namespace Inlinea.AssoAste.Backend.Features.Email;

public enum TipoCampo { Testo, Link, Blocco, Indirizzo }
public enum Impaginazione { Cliente, Interna, Nessuna }
public enum AreaEmail { Sito, Richieste, Firma }

public record RigaElenco(string Testo, string? Etichetta = null);

public record AllegatoGenerato(string NomeFile, string Mime, byte[] Contenuto);

/// <summary>Dati di un singolo invio: valori dei campi, elenchi per i blocchi, richiesta collegata, allegati generati.</summary>
public record ContestoEmail(
    IReadOnlyDictionary<string, string?> Valori,
    IReadOnlyDictionary<string, IReadOnlyList<RigaElenco>> Elenchi,
    Guid? IncidentId = null,
    IReadOnlyList<AllegatoGenerato>? Allegati = null,
    string? Autore = null)
{
    public static ContestoEmail Vuoto { get; } = new(new Dictionary<string, string?>(), new Dictionary<string, IReadOnlyList<RigaElenco>>());
}

/// <param name="Blocco">Solo per <see cref="TipoCampo.Blocco"/>: HTML già con escape, vuoto se non ci sono dati.</param>
/// <param name="EsempioElenco">Elenco di esempio per i blocchi che leggono l'elenco con la stessa chiave.</param>
public record CampoEmail(
    string Chiave, string Etichetta, TipoCampo Tipo, string Esempio, bool Obbligatorio = false,
    Func<ContestoEmail, string>? Blocco = null, IReadOnlyList<RigaElenco>? EsempioElenco = null);

public record TestoEmail(
    string MittenteIndirizzo, string? MittenteNome, string? RispondiA,
    string A, string? Cc, string? Ccn, bool CcnGenerale, bool UnaPerDestinatario,
    string Oggetto, string Corpo);

public record DefinizioneEmail(
    string Codice, string Nome, string Descrizione, AreaEmail Area, Impaginazione Impaginazione,
    IReadOnlyList<CampoEmail> Campi, TestoEmail Originale);

/// <summary>Catalogo fisso dei modelli email (come Permessi): codici, campi e testo originale. Il DB tiene solo i testi correnti.</summary>
public static partial class CatalogoEmail
{
    public static IReadOnlyList<DefinizioneEmail> Tutti { get; } = [.. ModelliSito(), .. ModelliRichieste(), .. ModelliFirma()];

    public static DefinizioneEmail? Trova(string codice) => Tutti.FirstOrDefault(d => d.Codice == codice);

    /// <summary>Valori ed elenchi di esempio: per anteprima e invio di prova.</summary>
    public static ContestoEmail Esempio(DefinizioneEmail d) => Esempio(d.Campi);

    public static ContestoEmail Esempio(IReadOnlyList<CampoEmail> campi) => new(
        campi.Where(c => c.Tipo != TipoCampo.Blocco).ToDictionary(c => c.Chiave, c => (string?)c.Esempio),
        campi.Where(c => c.EsempioElenco is not null).ToDictionary(c => c.Chiave, c => c.EsempioElenco!));
}
