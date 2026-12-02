using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

// Esito della busta DocuSign, chiamato dal webhook. Idempotente: DocuSign può ripetere gli eventi.
public partial class ContrattoService
{
    /// <summary>Busta firmata: scarica il PDF, segna il contratto firmato e, per la Carta, il pagamento se DocuSign lo conferma.</summary>
    public async Task BustaCompletata(string envelopeId, string? statoPagamento, CancellationToken ct)
    {
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.DocuSignEnvelopeId == envelopeId, ct);
        if (i is null) { await BustaSuperataCompletata(envelopeId, statoPagamento, ct); return; }
        if (i.Contratto == StatoContratto.Firmato) return;

        var pdf = await docusign.ScaricaFirmato(envelopeId, ct);
        var a = new Attivita
        {
            IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Origine = OrigineAttivita.Sistema, Autore = "DocuSign",
            Oggetto = "Contratto firmato in DocuSign",
        };
        a.Allegati.Add(new AttivitaAllegato
        {
            AttivitaId = a.Id, NomeFile = NomeFile(i), Mime = MimePdf, Dimensione = pdf.LongLength,
            Percorso = await storage.Salva(RichiesteContract.TicketNumber(i), NomeFile(i), new MemoryStream(pdf), ct),
        });
        db.Attivita.Add(a);
        i.Contratto = StatoContratto.Firmato;
        i.AggiornatoIl = DateTime.UtcNow;

        var avvisi = new List<string>();
        var pagatoOra = false;
        if (i.MetodoPagamento == MetodoPagamento.Carta)
        {
            // Il valore reale di paymentDetails.status a pagamento riuscito è da confermare nel test in demo.
            if (string.Equals(statoPagamento, "payment_complete", StringComparison.OrdinalIgnoreCase) || string.Equals(statoPagamento, "paid", StringComparison.OrdinalIgnoreCase))
            {
                pagatoOra = true;
                i.StatoPagamento = StatoPagamento.Pagato;
                Registra(i, "Pagamento con carta ricevuto in DocuSign", null);
            }
            else avvisi.Add("Contratto firmato ma pagamento con carta non confermato da DocuSign: verificare.");
        }
        if (i.StatoId != InAttesaAttivazione)
            avvisi.Add($"Contratto firmato{(pagatoOra ? " e pagato" : "")} su una richiesta non più in attesa di attivazione: valutare il rimborso.");

        // Prima il salvataggio: se fallisce DocuSign ritenta e non parte nessun avviso doppio.
        await SalvaEAttiva(i, ct);
        foreach (var testo in avvisi) await AvvisaStaff(i, testo, ct);
    }

    /// <summary>Busta non più collegata a una richiesta (reinvio o annullo mentre il cliente firmava): se tracciata in timeline avvisa lo staff, senza cambiare stato.</summary>
    async Task BustaSuperataCompletata(string envelopeId, string? statoPagamento, CancellationToken ct)
    {
        var riga = $"Busta: {envelopeId}";
        var invio = await db.Attivita.FirstOrDefaultAsync(a => a.Oggetto == "Contratto inviato per la firma (DocuSign)" && a.Corpo!.Contains(riga), ct);
        if (invio is null) { log.LogWarning("Webhook DocuSign: busta {Envelope} completata ma né corrente né tracciata", envelopeId); return; }
        const string oggetto = "Busta superata firmata dal cliente";
        if (await db.Attivita.AnyAsync(a => a.IncidentId == invio.IncidentId && a.Oggetto == oggetto && a.Corpo!.Contains(envelopeId), ct)) return;
        var i = await db.Incidenti.Include(x => x.Contatto).FirstOrDefaultAsync(x => x.Id == invio.IncidentId, ct);
        if (i is null) return;
        Registra(i, oggetto, string.IsNullOrWhiteSpace(statoPagamento) ? riga : $"{riga}\nPagamento: {statoPagamento}");
        await db.SaveChangesAsync(ct);
        await AvvisaStaff(i, "Il cliente ha firmato (ed eventualmente pagato) una busta DocuSign superata da un reinvio o annullata: verificare ed eventualmente rimborsare.", ct);
    }

    /// <summary>Il cliente ha rifiutato la firma: contratto rifiutato, motivo in timeline, avviso allo staff.</summary>
    public async Task BustaRifiutata(string envelopeId, string? motivo, CancellationToken ct)
    {
        var i = await db.Incidenti.FirstOrDefaultAsync(x => x.DocuSignEnvelopeId == envelopeId, ct);
        if (i is null || i.Contratto == StatoContratto.Rifiutato) return;

        i.Contratto = StatoContratto.Rifiutato;
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Contratto rifiutato dal cliente", motivo);
        await db.SaveChangesAsync(ct);
        await AvvisaStaff(i, $"Il cliente ha rifiutato il contratto in DocuSign. Motivo: {motivo ?? "non indicato"}", ct);
    }
}
