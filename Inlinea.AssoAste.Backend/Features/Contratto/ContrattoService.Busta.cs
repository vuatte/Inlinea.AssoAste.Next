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
        if (i is null || i.Contratto == StatoContratto.Firmato) return;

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
        if (i.MetodoPagamento == MetodoPagamento.Carta)
        {
            if (string.Equals(statoPagamento, "paid", StringComparison.OrdinalIgnoreCase))
            {
                i.StatoPagamento = StatoPagamento.Pagato;
                Registra(i, "Pagamento con carta ricevuto in DocuSign", null);
            }
            else avvisi.Add("Contratto firmato ma pagamento con carta non confermato da DocuSign: verificare.");
        }
        if (i.StatoId != InAttesaAttivazione)
            avvisi.Add("Contratto firmato (e pagato) su una richiesta non più in attesa di attivazione: valutare il rimborso.");

        // Prima il salvataggio: se fallisce DocuSign ritenta e non parte nessun avviso doppio.
        await SalvaEAttiva(i, ct);
        foreach (var testo in avvisi) await AvvisaStaff(i, testo, ct);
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
