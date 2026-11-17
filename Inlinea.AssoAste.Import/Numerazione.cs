using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Import;

/// <summary>Dopo l'import le nuove richieste ripartono dopo l'ultimo numero di ticket del CRM (niente numeri/cartelle uguali).</summary>
public static class Numerazione
{
    public static long ProssimoNumero(IEnumerable<string?> ticketCrm, long maxNumeroAttuale)
    {
        var max = maxNumeroAttuale;
        foreach (var t in ticketCrm)
            // Stesse posizioni di FileSystemAllegatoStorage.Gruppo: "CAS-NNNNN-…".
            if (t is { Length: >= 9 } && int.TryParse(t.AsSpan(4, 5), out var n) && n > max) max = n;
        return max + 1;
    }

    /// <summary>
    /// Solo SQL Server: riavvia la sequence crm.NumeroIncident se il prossimo numero calcolato è più avanti.
    /// Restituisce null se fatto o non necessario, altrimenti un avviso con il comando da far eseguire a un account con
    /// diritti (il login dell'applicazione di norma non vede né modifica la sequence, come per le migration).
    /// </summary>
    public static async Task<string?> Riallinea(AssoAsteDbContext db, CancellationToken ct)
    {
        var ticket = await db.Incidenti.Where(i => i.TicketNumberCrm != null).Select(i => i.TicketNumberCrm).ToListAsync(ct);
        var maxNumero = await db.Incidenti.MaxAsync(i => (long?)i.Numero, ct) ?? 0;
        var prossimo = ProssimoNumero(ticket, maxNumero);
        var comando = "ALTER SEQUENCE [crm].[NumeroIncident] RESTART WITH " + prossimo.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var avviso = $"Numerazione NON riallineata (permessi insufficienti): far eseguire da un account con diritti, se il valore corrente della sequence è minore: {comando}";
        var corrente = await db.Database
            .SqlQuery<long>($"SELECT CAST(current_value AS bigint) AS Value FROM sys.sequences WHERE name = 'NumeroIncident' AND SCHEMA_NAME(schema_id) = 'crm'")
            .ToListAsync(ct);
        if (corrente.Count == 0) return avviso; // metadati della sequence non visibili a questo login
        // current_value di una sequence mai usata è il valore iniziale, che verrà emesso: per questo ">" e non "> corrente + 1".
        if (prossimo <= corrente[0]) return null;
        try
        {
#pragma warning disable EF1003 // 'prossimo' è un long calcolato qui (ALTER SEQUENCE non accetta parametri): nessun input esterno.
            await db.Database.ExecuteSqlRawAsync(comando, ct);
#pragma warning restore EF1003
            return null;
        }
        catch (Microsoft.Data.SqlClient.SqlException) { return avviso; }
    }
}
