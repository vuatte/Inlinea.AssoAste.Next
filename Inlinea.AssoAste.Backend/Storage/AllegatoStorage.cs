namespace Inlinea.AssoAste.Backend.Storage;

public interface IAllegatoStorage
{
    /// <returns>Percorso relativo alla radice, da salvare in AttivitaAllegato.Percorso.</returns>
    Task<string> Salva(string ticketNumber, string nomeFile, Stream contenuto, CancellationToken ct = default);
    Stream Apri(string percorsoRelativo);
    /// <summary>Scrive (o riscrive) il file al percorso dato: usato dall'import dal CRM, che ai rilanci riscrive gli stessi file.</summary>
    Task Sovrascrivi(string percorsoRelativo, Stream contenuto, CancellationToken ct = default);
    bool Esiste(string percorsoRelativo, long dimensione);
    /// <summary>Cancella il file; nessun errore se non esiste.</summary>
    void Elimina(string percorsoRelativo);
}

/// <summary>
/// Allegati su filesystem con lo stesso schema del sito: {radice}\{gruppo}\{ticket}\{file}, dove il gruppo
/// raggruppa i ticket per migliaia ("CAS-01234-X" -> "01000"); ticket non standard -> "other".
/// </summary>
public class FileSystemAllegatoStorage(string radice) : IAllegatoStorage
{
    readonly string _radice = Path.GetFullPath(radice);

    public static string Gruppo(string ticketNumber) =>
        ticketNumber.Length >= 9 && int.TryParse(ticketNumber.AsSpan(4, 5), out var n) ? $"{n / 1000 * 1000:D5}" : "other";

    public async Task<string> Salva(string ticketNumber, string nomeFile, Stream contenuto, CancellationToken ct = default)
    {
        var nome = NomePulito(nomeFile);
        var cartellaTicket = CartellaTicket(ticketNumber);
        var rel = Path.Combine(Gruppo(ticketNumber), cartellaTicket, nome);
        // Mai sovrascrivere un file esistente: si aggiunge un suffisso.
        for (var i = 1; File.Exists(Completo(rel)); i++)
            rel = Path.Combine(Gruppo(ticketNumber), cartellaTicket, $"{Path.GetFileNameWithoutExtension(nome)}_{i}{Path.GetExtension(nome)}");
        var completo = Completo(rel);
        Directory.CreateDirectory(Path.GetDirectoryName(completo)!);
        await using var fs = new FileStream(completo, FileMode.CreateNew, FileAccess.Write);
        await contenuto.CopyToAsync(fs, ct);
        return rel;
    }

    public Stream Apri(string percorsoRelativo) => File.OpenRead(Completo(percorsoRelativo));

    /// <summary>Note importate dal CRM: {gruppo}\{ticket}\crm\{annotationid}_{file}, separate dai caricamenti del cliente.</summary>
    public static string PercorsoNotaCrm(string ticketNumber, Guid annotationId, string nomeFile) =>
        Path.Combine(Gruppo(ticketNumber), CartellaTicket(ticketNumber), "crm", $"{annotationId:N}_{NomePulito(nomeFile)}");

    public async Task Sovrascrivi(string percorsoRelativo, Stream contenuto, CancellationToken ct = default)
    {
        var completo = Completo(percorsoRelativo);
        Directory.CreateDirectory(Path.GetDirectoryName(completo)!);
        await using var fs = new FileStream(completo, FileMode.Create, FileAccess.Write);
        await contenuto.CopyToAsync(fs, ct);
    }

    public void Elimina(string percorsoRelativo)
    {
        var completo = Completo(percorsoRelativo);
        if (File.Exists(completo)) File.Delete(completo);
    }

    public bool Esiste(string percorsoRelativo, long dimensione)
    {
        var f = new FileInfo(Completo(percorsoRelativo));
        return f.Exists && f.Length == dimensione;
    }

    // Il nome arriva dall'esterno: si tiene solo l'ultimo segmento e si scartano i caratteri non validi.
    static string NomePulito(string nomeFile)
    {
        var nome = string.Concat(Path.GetFileName(nomeFile).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        return string.IsNullOrWhiteSpace(nome) ? "allegato" : nome;
    }

    static string CartellaTicket(string ticketNumber) =>
        string.Concat(ticketNumber.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));

    string Completo(string rel)
    {
        var p = Path.GetFullPath(Path.Combine(_radice, rel));
        if (!p.StartsWith(_radice + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Percorso fuori dalla radice degli allegati.");
        return p;
    }
}
