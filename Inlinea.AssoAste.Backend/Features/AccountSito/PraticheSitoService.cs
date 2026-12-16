using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Features.AccountSito;

public record PraticaSito(Guid Id, string Numero, DateTime CreataIl, IReadOnlyList<string> Prodotti, string? Ruolo,
    string Stato, bool StatoFinale, StatoContratto? Contratto, MetodoPagamento? MetodoPagamento, StatoPagamento StatoPagamento,
    string? MotivoRespinta, bool ContrattoScaricabile, bool ContabileCaricabile, bool Firmabile, string? UrlPagamento = null);

public record FileSito(string NomeFile, string Mime, Stream Contenuto);

/// <summary>
/// "Servizi acquistati" dell'area personale: le pratiche sono quelle del contatto collegato all'utente (Anagrafica.ContactId),
/// e ogni operazione su una pratica verifica che sia sua (il legacy non lo faceva).
/// </summary>
public class PraticheSitoService(AssoAsteDbContext db, IAllegatoStorage storage, ContrattoService contratto, IDocuSign docusign, IOptions<AccountSitoOptions> sito, ILogger<PraticheSitoService> log)
{
    const string OggettoRespinta = "Contabile del bonifico respinta";

    async Task<Guid?> ContattoDi(int utenteId, CancellationToken ct) =>
        await db.AnagraficheLegacy.AsNoTracking().Where(a => a.Id == utenteId).Select(a => a.ContactId).FirstOrDefaultAsync(ct);

    async Task<Incident?> Sua(int utenteId, Guid praticaId, CancellationToken ct) =>
        await ContattoDi(utenteId, ct) is { } c
            ? await db.Incidenti.AsNoTracking().FirstOrDefaultAsync(i => i.Id == praticaId && i.ContattoId == c, ct)
            : null;

    public async Task<IReadOnlyList<PraticaSito>> Elenco(int utenteId, CancellationToken ct)
    {
        if (await ContattoDi(utenteId, ct) is not { } contatto) return [];
        var pratiche = await db.Incidenti.AsNoTracking().Include(i => i.Righe).Include(i => i.Stato)
            .Where(i => i.ContattoId == contatto).OrderByDescending(i => i.CreatoIl).ToListAsync(ct);
        if (pratiche.Count == 0) return [];

        var ids = pratiche.Select(i => i.Id).ToList();
        var nomiContratto = pratiche.Select(ContrattoService.NomeFile).ToList();
        var conContratto = (await db.AttivitaAllegati.AsNoTracking()
            .Where(x => nomiContratto.Contains(x.NomeFile))
            .Join(db.Attivita.Where(a => ids.Contains(a.IncidentId)), x => x.AttivitaId, a => a.Id, (x, a) => new { a.IncidentId, x.NomeFile })
            .ToListAsync(ct)).Select(x => (x.IncidentId, x.NomeFile)).ToHashSet();
        var respinte = pratiche.Where(i => i.StatoPagamento == StatoPagamento.ContabileRespinta).Select(i => i.Id).ToList();
        Dictionary<Guid, string?> motivi = respinte.Count == 0 ? [] : (await db.Attivita.AsNoTracking()
            .Where(a => respinte.Contains(a.IncidentId) && a.Oggetto == OggettoRespinta).ToListAsync(ct))
            .GroupBy(a => a.IncidentId).ToDictionary(g => g.Key, g => g.MaxBy(a => a.Data)!.Corpo);

        return pratiche.Select(i => new PraticaSito(
            i.Id, RichiesteContract.TicketNumber(i), i.CreatoIl,
            i.Righe.Count > 0 ? i.Righe.Select(r => r.Nome).ToList() : i.Titolo is { } t ? [t] : [],
            i.Ruolo, i.Stato?.Nome ?? "", i.Stato?.Finale ?? false, i.Contratto, i.MetodoPagamento, i.StatoPagamento,
            motivi.GetValueOrDefault(i.Id),
            conContratto.Contains((i.Id, ContrattoService.NomeFile(i))),
            !(i.Stato?.Finale ?? false) && i.Contratto == StatoContratto.Firmato && i.MetodoPagamento == MetodoPagamento.Bonifico
                && i.StatoPagamento is StatoPagamento.DaPagare or StatoPagamento.ContabileRespinta,
            Firmabile(i),
            ContrattoService.Pagabile(i) && i.CodicePagamento != null && contratto.LinkPagamentoConfigurato ? contratto.UrlPagamento(i) : null)).ToList();
    }

    const int InAttesaAttivazione = 2;

    // Anche la richiesta deve essere ancora in attesa di attivazione: un annullo non riuscito non deve lasciare la firma aperta al cliente.
    static bool Firmabile(Incident i) => i.StatoId == InAttesaAttivazione && i.Contratto == StatoContratto.Inviato && i.DocuSignEnvelopeId != null && i.StatoPagamento != StatoPagamento.Pagato;

    /// <summary>URL di firma embedded (DocuSign) per la pratica dell'utente; null = pratica non sua. Ritorno sempre sul sito configurato.</summary>
    public async Task<string?> UrlFirma(int utenteId, Guid praticaId, CancellationToken ct)
    {
        if (await ContattoDi(utenteId, ct) is not { } c) return null;
        var i = await db.Incidenti.AsNoTracking().Include(x => x.Contatto).FirstOrDefaultAsync(x => x.Id == praticaId && x.ContattoId == c, ct);
        return i is null ? null : await UrlFirmaDi(i, ct);
    }

    /// <summary>
    /// Link /firma/{codice} dell'email AssoAste: chi ha il codice (lo stesso del link di pagamento) apre la firma senza accesso.
    /// Codice sbagliato, pratica non firmabile ed errore DocuSign danno la stessa pagina (nessuna informazione sull'esistenza).
    /// </summary>
    public async Task<string> AvviaFirma(string codice, CancellationToken ct)
    {
        var nonDisponibile = $"{sito.Value.UrlBase.TrimEnd('/')}/pagamento?esito=firma-non-disponibile";
        if (!ContrattoService.CodiceBenFormato(codice)) return nonDisponibile;
        var i = await db.Incidenti.AsNoTracking().Include(x => x.Contatto).FirstOrDefaultAsync(x => x.CodicePagamento == codice, ct);
        if (i is null)
        {
            log.LogInformation("Link di firma {Codice}…: nessuna pratica con questo codice", codice[..6]);
            return nonDisponibile;
        }
        try { return await UrlFirmaDi(i, ct); }
        catch (ContrattoNonValidoException e)
        {
            // Per l'assistenza: perché il cliente vede "non disponibile" (l'errore DocuSign è già nel log come errore).
            log.LogInformation("Link di firma per la pratica {Ticket}: firma non disponibile ({Motivo})", RichiesteContract.TicketNumber(i), e.Message);
            return nonDisponibile;
        }
    }

    /// <summary>Pratica con Contatto caricato; lancia ContrattoNonValidoException se non firmabile o se DocuSign non risponde.</summary>
    async Task<string> UrlFirmaDi(Incident i, CancellationToken ct)
    {
        var praticaId = i.Id;
        if (!Firmabile(i)) throw new ContrattoNonValidoException("Il contratto non è più in attesa di firma.");
        if (i.Contatto is not { Email: { Length: > 0 } mail } k) throw new ContrattoNonValidoException("Il cliente non ha un indirizzo email.");
        var nome = string.Join(' ', new[] { k.Nome ?? k.RagioneSociale, k.Cognome }.Where(x => !string.IsNullOrWhiteSpace(x)));
        try { return await docusign.UrlFirma(i.DocuSignEnvelopeId!, new FirmatarioBusta(k.Id, nome, mail), $"{sito.Value.UrlBase.TrimEnd('/')}/contrattofirmato?pratica={praticaId}", ct); }
        catch (DocuSignException e)
        {
            log.LogError(e, "Firma DocuSign non disponibile per la pratica {Pratica}", praticaId);
            throw new ContrattoNonValidoException("La firma non è al momento disponibile. Riprova più tardi o usa il link nell'email ricevuta."); // niente dettagli tecnici al cliente
        }
    }

    /// <summary>Il PDF più recente del contratto nella timeline (oggi quello inviato per la firma; con DocuSign il firmato).</summary>
    public async Task<FileSito?> Contratto(int utenteId, Guid praticaId, CancellationToken ct)
    {
        if (await Sua(utenteId, praticaId, ct) is not { } i) return null;
        var nome = ContrattoService.NomeFile(i);
        var allegato = await db.AttivitaAllegati.AsNoTracking()
            .Where(x => x.NomeFile == nome)
            .Join(db.Attivita.Where(a => a.IncidentId == i.Id), x => x.AttivitaId, a => a.Id, (x, a) => new { x.Percorso, a.Data })
            .OrderByDescending(x => x.Data).FirstOrDefaultAsync(ct);
        return allegato is null ? null : new FileSito(nome, ContrattoService.MimePdf, storage.Apri(allegato.Percorso));
    }

    /// <summary>false = pratica non dell'utente; le regole (firmato, bonifico, formato, 5 MB) sono quelle di ContrattoService.</summary>
    public async Task<bool> CaricaContabile(int utenteId, Guid praticaId, string nomeFile, Stream contenuto, long lunghezza, CancellationToken ct)
    {
        if (await Sua(utenteId, praticaId, ct) is null) return false;
        await contratto.CaricaContabile(praticaId, nomeFile, contenuto, lunghezza, null, null, ct);
        return true;
    }
}
