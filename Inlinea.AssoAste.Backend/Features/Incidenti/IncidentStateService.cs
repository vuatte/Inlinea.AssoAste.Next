using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Incidenti;

public class TransizioneNonValidaException(string message) : Exception(message);

/// <summary>Unico punto in cui cambia lo stato di una richiesta; ogni cambio scrive una riga di timeline.</summary>
public class IncidentStateService(AssoAsteDbContext db, AssegnazioneService assegnazione, IDocuSign? docusign = null)
{
    const int InAttesaAttivazione = 2;

    /// <param name="manuale">true se l'evento parte dallo staff: ammette anche le transizioni non automatiche.</param>
    /// <param name="assegnaA">account dello staff a cui assegnare la pratica nello stesso salvataggio (null = nessuna assegnazione).</param>
    public async Task<StatoIncident> Applica(Guid incidentId, string evento, string autore, bool manuale = false, string? motivo = null, CancellationToken ct = default, string? assegnaA = null)
    {
        var incident = await Carica(incidentId, ct);
        var t = await db.Transizioni.FirstOrDefaultAsync(x => x.DaStatoId == incident.StatoId && x.Evento == evento, ct)
            ?? throw new TransizioneNonValidaException($"Evento '{evento}' non ammesso dallo stato attuale.");
        if (!manuale && !t.Automatica)
            throw new TransizioneNonValidaException($"Evento '{evento}' riservato allo staff.");
        return await Muovi(incident, t.AStatoId, $"Evento {evento}", autore, motivo, assegnaA, ct);
    }

    /// <summary>Forzatura dello staff verso uno stato qualsiasi: motivo obbligatorio.</summary>
    public async Task<StatoIncident> Forza(Guid incidentId, int aStatoId, string motivo, string autore, CancellationToken ct = default, string? assegnaA = null)
    {
        if (string.IsNullOrWhiteSpace(motivo))
            throw new TransizioneNonValidaException("Il motivo e' obbligatorio per forzare lo stato.");
        var incident = await Carica(incidentId, ct);
        if (incident.StatoId == aStatoId)
            throw new TransizioneNonValidaException("La richiesta e' gia' in questo stato.");
        if (!await db.Stati.AnyAsync(s => s.Id == aStatoId, ct))
            throw new TransizioneNonValidaException("Stato inesistente.");
        return await Muovi(incident, aStatoId, "Forzatura manuale", autore, motivo, assegnaA, ct);
    }

    async Task<Incident> Carica(Guid id, CancellationToken ct) =>
        await db.Incidenti.Include(i => i.Stato).FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");

    async Task<StatoIncident> Muovi(Incident incident, int aStatoId, string causa, string autore, string? motivo, string? assegnaA, CancellationToken ct)
    {
        var da = incident.Stato!;
        var a = await db.Stati.FirstAsync(s => s.Id == aStatoId, ct);
        incident.StatoId = a.Id;
        incident.Stato = a;
        incident.AggiornatoIl = DateTime.UtcNow;
        db.Attivita.Add(new Attivita
        {
            IncidentId = incident.Id,
            Tipo = TipoAttivita.CambioStato,
            Origine = autore == "sistema" ? OrigineAttivita.Sistema : OrigineAttivita.Manuale,
            Autore = autore,
            Oggetto = $"{da.Nome} -> {a.Nome}",
            Corpo = string.IsNullOrWhiteSpace(motivo) ? causa : $"{causa}: {motivo}",
        });
        if (assegnaA is not null) await assegnazione.Assegna(incident, assegnaA, ct);
        // Best effort: se DocuSign non risponde il cambio di stato passa lo stesso e l'errore resta in timeline.
        if (da.Id == InAttesaAttivazione && incident.Contratto == StatoContratto.Inviato && incident.DocuSignEnvelopeId is { } env && docusign is not null)
        {
            string? errore = null;
            try { await docusign.Annulla(env, "Richiesta chiusa.", ct); }
            catch (BustaNonAnnullabileException) { }
            catch (DocuSignException e) { errore = e.Message; }
            if (errore is null)
            {
                incident.Contratto = StatoContratto.Generato;
                incident.DocuSignEnvelopeId = null;
            }
            db.Attivita.Add(new Attivita
            {
                IncidentId = incident.Id,
                Tipo = TipoAttivita.Sistema,
                Origine = OrigineAttivita.Sistema,
                Autore = "sistema",
                Oggetto = errore is null ? "Busta DocuSign annullata" : "Annullamento della busta DocuSign non riuscito",
                Corpo = errore ?? "La richiesta e' uscita dall'attesa di attivazione.",
            });
        }
        await db.SaveChangesAsync(ct);
        return a;
    }
}
