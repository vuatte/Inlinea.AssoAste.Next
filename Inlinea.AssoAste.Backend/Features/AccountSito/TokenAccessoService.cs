using System.Buffers.Text;
using System.Security.Cryptography;
using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.AccountSito;

/// <summary>Token monouso (magic link, attivazione, reset): in chiaro solo base64url verso l'utente, in DB solo SHA-256. Mai nei log.</summary>
public class TokenAccessoService(AssoAsteDbContext db, TimeProvider clock)
{
    const int Byte = 32;

    public static TimeSpan Durata(ScopoToken s) => s switch
    {
        ScopoToken.MagicLink => TimeSpan.FromMinutes(15),
        ScopoToken.Attivazione => TimeSpan.FromDays(7),
        ScopoToken.Reset => TimeSpan.FromHours(1),
        _ => throw new ArgumentOutOfRangeException(nameof(s)),
    };

    public async Task<string> Emetti(int anagraficaId, ScopoToken scopo, CancellationToken ct)
    {
        for (var tentativo = 0; ; tentativo++)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            foreach (var t in await Aperti(anagraficaId, ct, scopo)) t.UsatoIl = now;
            var grezzo = RandomNumberGenerator.GetBytes(Byte);
            db.TokenAccesso.Add(new TokenAccesso
            {
                Id = Guid.NewGuid(), AnagraficaId = anagraficaId, Scopo = scopo,
                HashToken = SHA256.HashData(grezzo), CreatoIl = now, ScadeIl = now + Durata(scopo),
            });
            try { await db.SaveChangesAsync(ct); return Base64Url.EncodeToString(grezzo); }
            catch (DbUpdateConcurrencyException) when (tentativo == 0) { StaccaToken(); } // un token aperto e' stato consumato nel frattempo: si ricarica e si riprova
        }
    }

    // Il concurrency token su UsatoIl garantisce che di due Consuma concorrenti ne riesca uno solo.
    public async Task<int?> Consuma(string token, ScopoToken scopo, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token) || !Base64Url.IsValid(token, out var len) || len != Byte) return null;
        var hash = SHA256.HashData(Base64Url.DecodeFromChars(token));
        var now = clock.GetUtcNow().UtcDateTime;
        var t = await db.TokenAccesso.FirstOrDefaultAsync(x => x.HashToken == hash && x.Scopo == scopo && x.UsatoIl == null && x.ScadeIl > now, ct);
        if (t is null) return null;
        t.UsatoIl = now;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { StaccaToken(); return null; } // gia' consumato da un'altra richiesta
        return t.AnagraficaId;
    }

    public async Task InvalidaTutti(int anagraficaId, CancellationToken ct)
    {
        for (var tentativo = 0; tentativo < 2; tentativo++)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            foreach (var t in await Aperti(anagraficaId, ct, null)) t.UsatoIl = now;
            try { await db.SaveChangesAsync(ct); return; }
            catch (DbUpdateConcurrencyException) { StaccaToken(); } // consumato nel frattempo: ricarica e riprova una volta
        }
    }

    public Task<int> EmessiDal(int anagraficaId, DateTime dal, CancellationToken ct) =>
        db.TokenAccesso.CountAsync(t => t.AnagraficaId == anagraficaId && t.CreatoIl >= dal, ct);

    Task<List<TokenAccesso>> Aperti(int anagraficaId, CancellationToken ct, ScopoToken? scopo) =>
        db.TokenAccesso.Where(t => t.AnagraficaId == anagraficaId && t.UsatoIl == null && (scopo == null || t.Scopo == scopo)).ToListAsync(ct);

    // Stacca solo i token: il contesto e' condiviso con altri servizi che possono avere modifiche in sospeso.
    void StaccaToken()
    {
        foreach (var e in db.ChangeTracker.Entries<TokenAccesso>().ToList()) e.State = EntityState.Detached;
    }
}
