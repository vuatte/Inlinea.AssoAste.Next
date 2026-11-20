using System.Security.Cryptography;
using System.Text;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.AccountSito;

public enum EsitoPassword { Ok, Errata, Bloccato, NonAttivo }

/// <summary>
/// Password del sito. Anagrafica_pwd resta SEMPRE l'SHA-512 legacy della password corrente (il vecchio sito e' ancora in produzione):
/// la conversione a PBKDF2 al login scrive solo crm.CredenzialeSito. Il PBKDF2 vale finche' CambioLegacyIl coincide con la data
/// di ultimo cambio nel legacy; se il vecchio sito la cambia, torna a valere il legacy.
/// </summary>
public class PasswordSito(AssoAsteDbContext db, TimeProvider clock)
{
    const int MaxTentativi = 10;
    static readonly TimeSpan DurataBlocco = TimeSpan.FromMinutes(15);
    static readonly PasswordHasher<AnagraficaLegacy> Hasher = new();
    static readonly Encoding Cp1252 = Crea1252(); // collation DB Latin1_General_CI_AS: HASHBYTES su varchar usa la code page 1252

    // Finche' il vecchio sito e' in produzione, i caratteri fuori cp1252 nell'hash legacy diventerebbero '?'.
    static readonly Encoding Cp1252Rigida = Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    static Encoding Crea1252()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252);
    }

    public static string? Valida(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 10) return "La password deve avere almeno 10 caratteri.";
        if (password.Length > 100) return "La password non puo' superare 100 caratteri.";
        if (!password.Any(char.IsLetter) || !password.Any(c => c is >= '0' and <= '9')) return "La password deve contenere almeno una lettera e un numero.";
        try { Cp1252Rigida.GetBytes(password); }
        catch (EncoderFallbackException) { return "La password contiene caratteri non supportati (es. emoji): usa solo lettere, numeri e simboli comuni."; }
        return null;
    }

    public static byte[] HashLegacy(string password) => SHA512.HashData(Cp1252.GetBytes(password));

    static readonly string HashFittizio = Hasher.HashPassword(new AnagraficaLegacy(), "fittizia");

    /// <summary>Contatore per i test: quante verifiche fittizie sono state eseguite.</summary>
    public int ProveFittizie { get; private set; }

    /// <summary>Un PBKDF2 di confronto, risultato scartato: pareggia i tempi dei rami "utente inesistente" e "esistente" (anti enumerazione).</summary>
    public void ProvaFittizia(string? password)
    {
        Hasher.VerifyHashedPassword(new AnagraficaLegacy(), HashFittizio, password ?? "");
        ProveFittizie++;
    }

    public async Task<EsitoPassword> Verifica(AnagraficaLegacy u, string password, CancellationToken ct)
    {
        if (u.Attivo != true) return EsitoPassword.NonAttivo;
        var now = clock.GetUtcNow().UtcDateTime;
        var cred = await db.CredenzialiSito.FirstOrDefaultAsync(c => c.AnagraficaId == u.Id, ct);
        if (cred?.BloccatoFino > now) return EsitoPassword.Bloccato;
        if (cred?.BloccatoFino <= now) { cred.TentativiFalliti = 0; cred.BloccatoFino = null; } // blocco scaduto: si riparte da zero
        var legacy = await db.PasswordLegacy.FirstOrDefaultAsync(p => p.IdAnagrafica == u.Id, ct);

        var ok = false;
        var daConvertire = false;
        if (cred is { Hash.Length: > 0 } && legacy is not null && cred.CambioLegacyIl == legacy.DataUltimoCambioPassword)
            ok = Hasher.VerifyHashedPassword(u, cred.Hash, password) != PasswordVerificationResult.Failed;
        else if (legacy is not null)
            daConvertire = ok = CryptographicOperations.FixedTimeEquals(legacy.Password, HashLegacy(password));

        // Riga segnaposto (Hash vuoto) per contare i tentativi di chi non e' ancora stato convertito.
        cred ??= db.CredenzialiSito.Add(new CredenzialeSito { AnagraficaId = u.Id, Hash = "" }).Entity;
        if (ok)
        {
            if (daConvertire)
            {
                cred.Hash = Hasher.HashPassword(u, password);
                cred.CambioLegacyIl = legacy!.DataUltimoCambioPassword;
                cred.Stamp = Guid.NewGuid();
            }
            cred.TentativiFalliti = 0;
            cred.BloccatoFino = null;
        }
        else
        {
            cred.TentativiFalliti++;
            if (cred.TentativiFalliti >= MaxTentativi) cred.BloccatoFino = now + DurataBlocco;
        }
        cred.AggiornatoIl = now;
        await db.SaveChangesAsync(ct);
        return ok ? EsitoPassword.Ok : EsitoPassword.Errata;
    }

    public async Task Imposta(AnagraficaLegacy u, string password, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        // Il vecchio sito scrive date locali in una colonna datetime: stessa data per legacy e CambioLegacyIl, al secondo.
        var locale = clock.GetLocalNow().DateTime;
        locale = locale.AddTicks(-(locale.Ticks % TimeSpan.TicksPerSecond));
        var legacy = await db.PasswordLegacy.FirstOrDefaultAsync(p => p.IdAnagrafica == u.Id, ct)
            ?? db.PasswordLegacy.Add(new AnagraficaPwdLegacy { IdAnagrafica = u.Id }).Entity;
        legacy.Password = HashLegacy(password);
        legacy.DataUltimoCambioPassword = locale;

        var cred = await db.CredenzialiSito.FirstOrDefaultAsync(c => c.AnagraficaId == u.Id, ct)
            ?? db.CredenzialiSito.Add(new CredenzialeSito { AnagraficaId = u.Id, Hash = "" }).Entity;
        cred.Hash = Hasher.HashPassword(u, password);
        cred.CambioLegacyIl = locale;
        cred.TentativiFalliti = 0;
        cred.BloccatoFino = null;
        cred.Stamp = Guid.NewGuid();
        cred.AggiornatoIl = now;
        await db.SaveChangesAsync(ct);
    }
}
