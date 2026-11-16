namespace Inlinea.AssoAste.Backend.Storage;

public interface IAllegatoStorage
{
    /// <returns>Percorso relativo alla radice, da salvare in AttivitaAllegato.Percorso.</returns>
    Task<string> Salva(string ticketNumber, string nomeFile, Stream contenuto, CancellationToken ct = default);
    Stream Apri(string percorsoRelativo);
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
        // Il nome arriva dal client: si tiene solo l'ultimo segmento e si scartano i caratteri non validi.
        var nome = string.Concat(Path.GetFileName(nomeFile).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (string.IsNullOrWhiteSpace(nome)) nome = "allegato";
        var cartellaTicket = string.Concat(ticketNumber.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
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

    string Completo(string rel)
    {
        var p = Path.GetFullPath(Path.Combine(_radice, rel));
        if (!p.StartsWith(_radice + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Percorso fuori dalla radice degli allegati.");
        return p;
    }
}
