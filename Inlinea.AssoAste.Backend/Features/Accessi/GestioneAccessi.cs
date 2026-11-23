using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Accessi;

public enum EsitoCodice { Ok, NonValido, Conflitto, NonTrovato }

/// <summary>Esito di un'operazione di gestione: il Codice permette all'endpoint di distinguere 400 / 404 / 409.</summary>
public record Esito(bool Ok, string? Messaggio, EsitoCodice Codice = EsitoCodice.Ok, Guid? Id = null)
{
    public static Esito Fatto(Guid? id = null) => new(true, null, EsitoCodice.Ok, id);
    public static Esito Errore(EsitoCodice codice, string messaggio) => new(false, messaggio, codice);
}

public record RuoloRequest(string Nome, string? Descrizione, string[] Permessi);

/// <summary>Regole di gestione di utenti e ruoli. Le modifiche valgono per gli utenti alla scadenza della cache di AccessoService (60 s).</summary>
public class GestioneAccessi(AssoAsteDbContext db)
{
    static string Norm(string s) => s.Trim().ToUpperInvariant();

    // Admin "effettivo" = utente attivo con ruolo Admin; ne deve restare sempre almeno uno.
    Task<bool> AltriAdminEffettiviAsync(Guid escludiUtenteId) =>
        db.UtentiApp.AnyAsync(u => u.Id != escludiUtenteId && u.Attivo && u.Ruoli.Any(r => r.RuoloId == Ruolo.AdminId));

    async Task<bool> RuoliEsistonoAsync(Guid[] ids) =>
        await db.Ruoli.CountAsync(r => ids.Contains(r.Id)) == ids.Length;

    public async Task<Esito> ImpostaRuoliAsync(Guid utenteId, Guid[] ruoloIds)
    {
        if (ruoloIds is null) return Esito.Errore(EsitoCodice.NonValido, "ruoloIds obbligatorio.");
        ruoloIds = ruoloIds.Distinct().ToArray();
        var u = await db.UtentiApp.Include(x => x.Ruoli).FirstOrDefaultAsync(x => x.Id == utenteId);
        if (u is null) return Esito.Errore(EsitoCodice.NonTrovato, "Utente non trovato.");
        if (!await RuoliEsistonoAsync(ruoloIds)) return Esito.Errore(EsitoCodice.NonValido, "Ruolo sconosciuto.");

        var eraAdminEffettivo = u.Attivo && u.Ruoli.Any(r => r.RuoloId == Ruolo.AdminId);
        if (eraAdminEffettivo && !ruoloIds.Contains(Ruolo.AdminId) && !await AltriAdminEffettiviAsync(u.Id))
            return Esito.Errore(EsitoCodice.Conflitto, "Non si puo' rimuovere il ruolo Admin all'ultimo amministratore attivo.");

        // Differenza di insiemi: le righe invariate non si toccano (chiave composta, niente Deleted+Added sulla stessa chiave).
        db.UtentiRuoli.RemoveRange(u.Ruoli.Where(r => !ruoloIds.Contains(r.RuoloId)).ToList());
        foreach (var r in ruoloIds.Where(r => u.Ruoli.All(x => x.RuoloId != r)))
            db.UtentiRuoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = r });
        await db.SaveChangesAsync();
        return Esito.Fatto(u.Id);
    }

    public async Task<Esito> ImpostaAttivoAsync(Guid utenteId, bool attivo)
    {
        var u = await db.UtentiApp.Include(x => x.Ruoli).FirstOrDefaultAsync(x => x.Id == utenteId);
        if (u is null) return Esito.Errore(EsitoCodice.NonTrovato, "Utente non trovato.");
        if (!attivo && u.Attivo && u.Ruoli.Any(r => r.RuoloId == Ruolo.AdminId) && !await AltriAdminEffettiviAsync(u.Id))
            return Esito.Errore(EsitoCodice.Conflitto, "Non si puo' disattivare l'ultimo amministratore attivo.");
        u.Attivo = attivo;
        await db.SaveChangesAsync();
        return Esito.Fatto(u.Id);
    }

    /// <summary>Crea in anticipo l'utente (al primo accesso AccessoService ritrovera' la stessa riga).</summary>
    public async Task<Esito> PreautorizzaAsync(string account, Guid[] ruoloIds)
    {
        account = (account ?? "").Trim();
        if (account.Length == 0) return Esito.Errore(EsitoCodice.NonValido, "Account obbligatorio.");
        if (ruoloIds is null) return Esito.Errore(EsitoCodice.NonValido, "ruoloIds obbligatorio.");
        ruoloIds = ruoloIds.Distinct().ToArray();
        if (!await RuoliEsistonoAsync(ruoloIds)) return Esito.Errore(EsitoCodice.NonValido, "Ruolo sconosciuto.");
        var norm = Norm(account);
        if (await db.UtentiApp.AnyAsync(x => x.Account.ToUpper() == norm))
            return Esito.Errore(EsitoCodice.Conflitto, "Account gia' presente.");

        var u = new UtenteApp { Account = account };
        foreach (var r in ruoloIds) u.Ruoli.Add(new UtenteRuolo { UtenteId = u.Id, RuoloId = r });
        db.UtentiApp.Add(u);
        await db.SaveChangesAsync();
        return Esito.Fatto(u.Id);
    }

    public async Task<Esito> CreaRuoloAsync(RuoloRequest r)
    {
        var errore = await ValidaAsync(r, null);
        if (errore is not null) return errore;
        var ruolo = new Ruolo { Nome = r.Nome.Trim(), Descrizione = r.Descrizione };
        ImpostaPermessi(ruolo, r.Permessi);
        db.Ruoli.Add(ruolo);
        await db.SaveChangesAsync();
        return Esito.Fatto(ruolo.Id);
    }

    public async Task<Esito> ModificaRuoloAsync(Guid id, RuoloRequest r)
    {
        var ruolo = await db.Ruoli.Include(x => x.Permessi).FirstOrDefaultAsync(x => x.Id == id);
        if (ruolo is null) return Esito.Errore(EsitoCodice.NonTrovato, "Ruolo non trovato.");
        // Admin resta intoccabile (evita di perdere la gestione accessi); degli altri ruoli di sistema (User) si cambiano
        // permessi e descrizione ma non il nome, che il Client usa come ruolo predefinito.
        if (ruolo.Id == Ruolo.AdminId) return Esito.Errore(EsitoCodice.Conflitto, "Il ruolo Admin non si modifica.");
        if (ruolo.Sistema && Norm(r?.Nome ?? "") != Norm(ruolo.Nome))
            return Esito.Errore(EsitoCodice.Conflitto, "Il nome dei ruoli di sistema non si modifica.");
        var errore = await ValidaAsync(r, id);
        if (errore is not null) return errore;

        ruolo.Nome = r.Nome.Trim();
        ruolo.Descrizione = r.Descrizione;
        var nuovi = r.Permessi.Distinct().ToList();
        db.RuoliPermessi.RemoveRange(ruolo.Permessi.Where(p => !nuovi.Contains(p.Permesso)).ToList());
        foreach (var p in nuovi.Where(p => ruolo.Permessi.All(x => x.Permesso != p)))
            db.RuoliPermessi.Add(new RuoloPermesso { RuoloId = ruolo.Id, Permesso = p });
        await db.SaveChangesAsync();
        return Esito.Fatto(ruolo.Id);
    }

    public async Task<Esito> EliminaRuoloAsync(Guid id)
    {
        var ruolo = await db.Ruoli.Include(x => x.Permessi).FirstOrDefaultAsync(x => x.Id == id);
        if (ruolo is null) return Esito.Errore(EsitoCodice.NonTrovato, "Ruolo non trovato.");
        if (ruolo.Sistema) return Esito.Errore(EsitoCodice.Conflitto, "I ruoli di sistema non si eliminano.");
        if (await db.UtentiRuoli.AnyAsync(x => x.RuoloId == id)) return Esito.Errore(EsitoCodice.Conflitto, "Il ruolo ha utenti assegnati.");
        db.RuoliPermessi.RemoveRange(ruolo.Permessi);
        db.Ruoli.Remove(ruolo);
        await db.SaveChangesAsync();
        return Esito.Fatto(id);
    }

    async Task<Esito?> ValidaAsync(RuoloRequest r, Guid? idCorrente)
    {
        if (r?.Permessi is null) return Esito.Errore(EsitoCodice.NonValido, "permessi obbligatorio.");
        if (string.IsNullOrWhiteSpace(r.Nome)) return Esito.Errore(EsitoCodice.NonValido, "Nome obbligatorio.");
        var sconosciuti = r.Permessi.Except(Permessi.Tutti).ToList();
        if (sconosciuti.Count > 0) return Esito.Errore(EsitoCodice.NonValido, $"Permesso sconosciuto: {string.Join(", ", sconosciuti)}.");
        var norm = Norm(r.Nome);
        if (await db.Ruoli.AnyAsync(x => x.Id != idCorrente && x.Nome.ToUpper() == norm))
            return Esito.Errore(EsitoCodice.Conflitto, "Esiste gia' un ruolo con questo nome.");
        return null;
    }

    static void ImpostaPermessi(Ruolo ruolo, string[] permessi)
    {
        foreach (var p in permessi.Distinct()) ruolo.Permessi.Add(new RuoloPermesso { RuoloId = ruolo.Id, Permesso = p });
    }
}
