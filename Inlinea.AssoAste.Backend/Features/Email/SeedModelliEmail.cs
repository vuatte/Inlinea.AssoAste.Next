using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Email;

/// <summary>All'avvio crea i modelli del catalogo che mancano nel DB, con il testo originale. Non tocca quelli esistenti.</summary>
public static class SeedModelliEmail
{
    public static async Task<int> Esegui(AssoAsteDbContext db, CancellationToken ct = default)
    {
        var presenti = await db.ModelliEmail.Select(m => m.Codice).ToListAsync(ct);
        var nuovi = CatalogoEmail.Tutti.Where(d => !presenti.Contains(d.Codice)).ToList();
        foreach (var d in nuovi)
        {
            var m = new ModelloEmail { Codice = d.Codice, MittenteIndirizzo = "", A = "", Oggetto = "", Corpo = "", Attivo = true };
            EmailService.Applica(m, d.Originale);
            db.ModelliEmail.Add(m);
        }
        await db.SaveChangesAsync(ct);
        return nuovi.Count;
    }
}
