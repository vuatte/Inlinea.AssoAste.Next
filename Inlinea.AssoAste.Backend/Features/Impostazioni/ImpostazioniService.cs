using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Impostazioni;

/// <summary>Impostazioni modificabili dal pannello. Chiave mancante o valore non valido = default.</summary>
public class ImpostazioniService(AssoAsteDbContext db)
{
    public const string ChiaveCanaleEmailFirma = "Firma.CanaleEmail";

    public async Task<Impostazione?> Riga(CancellationToken ct) =>
        await db.Impostazioni.AsNoTracking().FirstOrDefaultAsync(i => i.Chiave == ChiaveCanaleEmailFirma, ct);

    public async Task<CanaleEmailFirma> CanaleEmailFirma(CancellationToken ct) =>
        Enum.TryParse<CanaleEmailFirma>((await Riga(ct))?.Valore, ignoreCase: false, out var c) && Enum.IsDefined(c)
            ? c : Data.CanaleEmailFirma.DocuSign;

    public async Task ImpostaCanaleEmailFirma(CanaleEmailFirma valore, string? utente, CancellationToken ct)
    {
        var riga = await db.Impostazioni.FirstOrDefaultAsync(i => i.Chiave == ChiaveCanaleEmailFirma, ct);
        if (riga is null) db.Impostazioni.Add(riga = new Impostazione { Chiave = ChiaveCanaleEmailFirma, Valore = "" });
        riga.Valore = valore.ToString();
        riga.ModificatoDa = utente;
        riga.ModificatoIl = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
