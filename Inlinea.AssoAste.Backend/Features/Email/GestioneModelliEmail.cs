using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Email;

public record ModelloEmailRiga(string Codice, string Nome, string Descrizione, AreaEmail Area, bool Attivo, DateTime? ModificatoIl, string? ModificatoDa, bool Modificato);
public record CampoEmailDto(string Chiave, string Etichetta, TipoCampo Tipo, string Esempio, bool Obbligatorio);
public record AllegatoModelloDto(Guid Id, string NomeFile, string? Mime, long Dimensione, DateTime CaricatoIl);
public record ModelloEmailDettaglio(
    string Codice, string Nome, string Descrizione, AreaEmail Area, Impaginazione Impaginazione,
    IReadOnlyList<CampoEmailDto> Campi, TestoEmail Testo, bool Attivo, IReadOnlyList<AllegatoModelloDto> Allegati,
    DateTime? ModificatoIl, string? ModificatoDa);
public record SalvaModelloRequest(TestoEmail Testo, bool Attivo);

public sealed record AllegatoAperto(Stream Stream, string NomeFile, string? Mime) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Stream.DisposeAsync();
}

/// <summary>Operazioni del back-office sui modelli email (testi e allegati). L'invio sta in EmailService.</summary>
public class GestioneModelliEmail(AssoAsteDbContext db, IAllegatoStorage storage)
{
    public const long MaxAllegato = 10L * 1024 * 1024;

    static DateTime? Utc(DateTime? d) => d is { } x ? DateTime.SpecifyKind(x, DateTimeKind.Utc) : null;

    static bool Modificato(DefinizioneEmail d, ModelloEmail m)
    {
        var t = EmailService.TestoDa(m);
        return t != d.Originale && t != d.Originale with { Corpo = MotoreEmail.Sanifica(d.Originale.Corpo) };
    }

    public async Task<IReadOnlyList<ModelloEmailRiga>> Elenco(CancellationToken ct = default)
    {
        var modelli = await db.ModelliEmail.AsNoTracking().ToDictionaryAsync(m => m.Codice, ct);
        return CatalogoEmail.Tutti.Where(d => modelli.ContainsKey(d.Codice)).Select(d =>
        {
            var m = modelli[d.Codice];
            return new ModelloEmailRiga(d.Codice, d.Nome, d.Descrizione, d.Area, m.Attivo, Utc(m.ModificatoIl), m.ModificatoDa, Modificato(d, m));
        }).ToList();
    }

    public async Task<ModelloEmailDettaglio?> Dettaglio(string codice, CancellationToken ct = default)
    {
        if (CatalogoEmail.Trova(codice) is not { } d) return null;
        if (await db.ModelliEmail.AsNoTracking().Include(x => x.Allegati).FirstOrDefaultAsync(x => x.Codice == codice, ct) is not { } m) return null;
        return new ModelloEmailDettaglio(d.Codice, d.Nome, d.Descrizione, d.Area, d.Impaginazione,
            d.Campi.Select(c => new CampoEmailDto(c.Chiave, c.Etichetta, c.Tipo, c.Esempio, c.Obbligatorio)).ToList(),
            EmailService.TestoDa(m), m.Attivo,
            m.Allegati.OrderBy(a => a.NomeFile).Select(a => new AllegatoModelloDto(a.Id, a.NomeFile, a.Mime, a.Dimensione, Utc(a.CaricatoIl)!.Value)).ToList(),
            Utc(m.ModificatoIl), m.ModificatoDa);
    }

    public async Task<Esito> Salva(string codice, SalvaModelloRequest req, string? utente, CancellationToken ct = default)
    {
        if (CatalogoEmail.Trova(codice) is not { } d || await db.ModelliEmail.FindAsync([codice], ct) is not { } m)
            return Esito.Errore(EsitoCodice.NonTrovato, "Modello non trovato.");
        var t = req.Testo with { Corpo = MotoreEmail.Sanifica(req.Testo.Corpo ?? "") };
        var errori = MotoreEmail.Valida(d, t);
        if (errori.Count > 0) return Esito.Errore(EsitoCodice.NonValido, string.Join(" ", errori));
        EmailService.Applica(m, t);
        m.Attivo = req.Attivo;
        m.ModificatoDa = utente;
        m.ModificatoIl = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Esito.Fatto();
    }

    public async Task<Esito> Ripristina(string codice, string? utente, CancellationToken ct = default)
    {
        if (CatalogoEmail.Trova(codice) is not { } d || await db.ModelliEmail.FindAsync([codice], ct) is not { } m)
            return Esito.Errore(EsitoCodice.NonTrovato, "Modello non trovato.");
        EmailService.Applica(m, d.Originale);
        m.ModificatoDa = utente;
        m.ModificatoIl = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Esito.Fatto();
    }

    public async Task<Esito> CaricaAllegato(string codice, string nome, string? mime, Stream contenuto, long lunghezza, string? utente, CancellationToken ct = default)
    {
        if (lunghezza > MaxAllegato) return Esito.Errore(EsitoCodice.NonValido, "Il file supera 10 MB.");
        if (lunghezza <= 0) return Esito.Errore(EsitoCodice.NonValido, "Il file è vuoto.");
        if (await db.ModelliEmail.FindAsync([codice], ct) is null) return Esito.Errore(EsitoCodice.NonTrovato, "Modello non trovato.");
        var nomeFile = NomePulito(nome);
        var a = new ModelloEmailAllegato { ModelloCodice = codice, NomeFile = nomeFile, Mime = mime, Dimensione = lunghezza, Percorso = "", CaricatoDa = utente };
        a.Percorso = Path.Combine("modelli-email", codice, $"{a.Id:N}_{nomeFile}");
        await storage.Sovrascrivi(a.Percorso, contenuto, ct);
        db.ModelliEmailAllegati.Add(a);
        await db.SaveChangesAsync(ct);
        return Esito.Fatto(a.Id);
    }

    public async Task<Esito> EliminaAllegato(string codice, Guid id, CancellationToken ct = default)
    {
        if (await db.ModelliEmailAllegati.FirstOrDefaultAsync(a => a.Id == id && a.ModelloCodice == codice, ct) is not { } a)
            return Esito.Errore(EsitoCodice.NonTrovato, "Allegato non trovato.");
        storage.Elimina(a.Percorso);
        db.ModelliEmailAllegati.Remove(a);
        await db.SaveChangesAsync(ct);
        return Esito.Fatto();
    }

    public async Task<AllegatoAperto?> ApriAllegato(string codice, Guid id, CancellationToken ct = default) =>
        await db.ModelliEmailAllegati.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.ModelloCodice == codice, ct) is { } a
            ? new AllegatoAperto(storage.Apri(a.Percorso), a.NomeFile, a.Mime)
            : null;

    static string NomePulito(string nome)
    {
        var n = string.Concat(Path.GetFileName(nome).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        return string.IsNullOrWhiteSpace(n) ? "allegato" : n;
    }
}
