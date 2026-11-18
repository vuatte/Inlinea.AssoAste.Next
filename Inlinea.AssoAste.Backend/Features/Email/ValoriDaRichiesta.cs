using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Email;

/// <summary>Anteprima su una richiesta reale: sovrascrive gli esempi con i dati anagrafici e di pratica; link, voucher e dati dei form restano di esempio.</summary>
public static class ValoriDaRichiesta
{
    public static async Task<ContestoEmail?> Carica(AssoAsteDbContext db, Guid incidentId, ContestoEmail esempio, CancellationToken ct = default)
    {
        var i = await db.Incidenti.AsNoTracking().Include(x => x.Contatto).Include(x => x.Righe).FirstOrDefaultAsync(x => x.Id == incidentId, ct);
        if (i is null) return null;

        var valori = new Dictionary<string, string?>(esempio.Valori);
        void Imposta(string k, string? v) { if (valori.ContainsKey(k)) valori[k] = v ?? ""; }
        var c = i.Contatto;
        Imposta("Cliente.Nome", c?.Nome ?? c?.RagioneSociale);
        Imposta("Cliente.Cognome", c?.Cognome);
        Imposta("Cliente.Email", c?.Email);
        Imposta("Richiesta.Ticket", RichiesteContract.TicketNumber(i));
        Imposta("Richiesta.Ruolo", string.IsNullOrWhiteSpace(i.AnnoProcedura) ? i.NumeroProcedura : $"{i.NumeroProcedura}/{i.AnnoProcedura}");
        Imposta("Richiesta.IdAsta", i.IdAsta);

        var righe = i.Righe.Select(r => new RigaElenco(r.Nome)).ToList();
        var elenchi = new Dictionary<string, IReadOnlyList<RigaElenco>>(esempio.Elenchi);
        foreach (var k in new[] { "Elenco.Servizi", "Elenco.Pacchetti" })
            if (elenchi.ContainsKey(k)) elenchi[k] = righe;

        return esempio with { Valori = valori, Elenchi = elenchi, IncidentId = i.Id };
    }
}
