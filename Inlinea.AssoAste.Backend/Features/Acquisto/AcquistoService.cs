using System.Net.Mail;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Acquisto;

/// <summary>Acquisto dal sito. Prodotti: id del nuovo catalogo o id CRM (LegacyCrmId), come li conosce il sito.</summary>
public record AcquistoRequest(
    string Email, string? Nome, string? Cognome, string? Cellulare, DatiFatturazione Fatturazione, MetodoPagamento? PreferenzaPagamento,
    int? TipoPacchetto, string? Descrizione, string? Ruolo, string? NumeroProcedura, string? AnnoProcedura, string? Lotto, string? IdAsta,
    Guid? TribunaleId, Guid? TipoProceduraId, DateTime? TerminePresentazioneOfferte, List<Guid> Prodotti);

public record AcquistoCreato(Guid IncidentId, string Ticket, Guid ContattoId);

public class AcquistoNonValidoException(string message) : Exception(message);

/// <summary>Crea contatto, richiesta e righe con un solo SaveChanges: o tutto o niente (spec contratto-pagamenti, par. 6).</summary>
public class AcquistoService(AssoAsteDbContext db)
{
    const int Creata = 1, InAttesaAttivazione = 2;

    /// <param name="staff">Account di chi la inserisce dal back-office (cliente al telefono): firma la timeline e diventa assegnatario. Null = dal sito.</param>
    /// <param name="contattoId">Cliente scelto dallo staff (dalla sua scheda): la richiesta va a lui anche se altri contatti hanno la stessa email.</param>
    public async Task<AcquistoCreato> Crea(AcquistoRequest r, CancellationToken ct = default, string? staff = null, Guid? contattoId = null)
    {
        var email = r.Email?.Trim() ?? "";
        if (!MailAddress.TryCreate(email, out var indirizzo) || indirizzo.Address != email)
            throw new AcquistoNonValidoException("Indirizzo email non valido.");
        if (r.Prodotti is not { Count: > 0 })
            throw new AcquistoNonValidoException("Nessun prodotto selezionato.");
        if (r.PreferenzaPagamento is not { } preferenza || !Enum.IsDefined(preferenza))
            throw new AcquistoNonValidoException("Preferenza di pagamento mancante o non valida.");

        var fatturazione = r.Fatturazione ?? new DatiFatturazione(); // il JSON può mandarla null
        var ids = r.Prodotti.Distinct().ToList();
        // Anche i disattivati: un Bollo (anche vecchio) nel carrello si ignora, non fa fallire l'acquisto.
        var catalogo = await db.Prodotti.Where(p => ids.Contains(p.Id) || (p.LegacyCrmId != null && ids.Contains(p.LegacyCrmId.Value)))
            .ToListAsync(ct);
        Prodotto? Trova(Guid id) => catalogo.FirstOrDefault(p => p.Id == id || p.LegacyCrmId == id);
        if (ids.Where(id => Trova(id) is not { } p || (!p.Attivo && !p.BolloDigitale)).Select(id => (Guid?)id).FirstOrDefault() is { } mancante)
            throw new AcquistoNonValidoException($"Prodotto non disponibile: {mancante}");
        // Il Bollo lo decide il Backend: quello eventualmente inviato dal sito (carrello) si ignora.
        var prodotti = ids.Select(id => Trova(id)!).Where(p => !p.BolloDigitale).DistinctBy(p => p.Id).ToList();
        if (prodotti.Count == 0) throw new AcquistoNonValidoException("Nessun prodotto selezionato.");
        var righe = prodotti.Any(p => p.RichiedeBollo)
            ? prodotti.Append(await db.Prodotti.FirstOrDefaultAsync(p => p.BolloDigitale && p.Attivo, ct)
                ?? throw new InvalidOperationException("Prodotto Bollo Digitale non configurato.")).ToList()
            : prodotti;

        var contatto = contattoId is { } cid
            ? await db.Contatti.FirstOrDefaultAsync(c => c.Id == cid, ct) ?? throw new AcquistoNonValidoException("Cliente non trovato.")
            : await ContattoPerEmail(email, ct);
        if (contatto is null)
        {
            var f = fatturazione;
            contatto = new Contatto
            {
                Email = email, Nome = r.Nome, Cognome = r.Cognome, Cellulare = r.Cellulare, RagioneSociale = f.RagioneSociale,
                PartitaIva = f.PartitaIva, CodiceFiscale = f.CodiceFiscale, CodiceSdi = f.CodiceSdi, Pec = f.Pec,
                Indirizzo = f.Indirizzo, Comune = f.Comune, Cap = f.Cap, Provincia = f.Provincia,
            };
            db.Contatti.Add(contatto);
        }

        var i = new Incident
        {
            ContattoId = contatto.Id, StatoId = InAttesaAttivazione, Titolo = Titolo(prodotti),
            Descrizione = r.Descrizione, TipoPacchetto = r.TipoPacchetto, PreferenzaPagamento = preferenza,
            Fatturazione = Copia(fatturazione), Ruolo = r.Ruolo, NumeroProcedura = r.NumeroProcedura, AnnoProcedura = r.AnnoProcedura,
            Lotto = r.Lotto, IdAsta = r.IdAsta, TribunaleId = r.TribunaleId, TipoProceduraId = r.TipoProceduraId,
            TerminePresentazioneOfferte = r.TerminePresentazioneOfferte,
        };
        i.Righe.AddRange(righe.Select(p => new IncidentRiga
        {
            IncidentId = i.Id, ProdottoId = p.Id, Nome = p.Nome, Prezzo = p.Prezzo, AliquotaIva = p.AliquotaIva, Quantita = 1,
        }));
        var nomi = await db.Stati.Where(s => s.Id == Creata || s.Id == InAttesaAttivazione).ToDictionaryAsync(s => s.Id, s => s.Nome, ct);
        i.Attivita.Add(new Attivita
        {
            IncidentId = i.Id, Tipo = TipoAttivita.CambioStato, Origine = OrigineAttivita.Sistema, Autore = staff ?? "sistema",
            Oggetto = $"{nomi.GetValueOrDefault(Creata, "Creata")} -> {nomi.GetValueOrDefault(InAttesaAttivazione, "In attesa di attivazione")}",
            Corpo = staff is null ? "Acquisto dal sito" : "Inserita dallo staff",
        });
        if (staff is not null) db.IncidentAssegnatari.Add(new IncidentAssegnatario { IncidentId = i.Id, Account = staff });
        db.Incidenti.Add(i);
        await db.SaveChangesAsync(ct);
        return new AcquistoCreato(i.Id, RichiesteContract.TicketNumber(i), contatto.Id);
    }

    /// <summary>Il contatto a cui l'acquisto con questa email si collega (anche per precompilare il form dello staff).</summary>
    public Task<Contatto?> ContattoPerEmail(string email, CancellationToken ct = default)
    {
        var emailMinuscola = email.Trim().ToLowerInvariant();
        // Il CRM ha contatti doppi per email: scelta stabile, prima quello collegato all'account del sito, poi l'attivo.
        return db.Contatti.Where(c => c.Email != null && c.Email.Trim().ToLower() == emailMinuscola)
            .OrderByDescending(c => c.AnagraficaGlobalId != null).ThenByDescending(c => c.Attivo).ThenBy(c => c.Id)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>La colonna Titolo è lunga al massimo 500 caratteri (AssoAsteDbContext).</summary>
    static string Titolo(List<Prodotto> prodotti)
    {
        var t = string.Join(", ", prodotti.Select(p => p.Nome));
        return t.Length <= 500 ? t : t[..500];
    }

    static DatiFatturazione Copia(DatiFatturazione f) => new()
    {
        Nome = f.Nome, Cognome = f.Cognome, RagioneSociale = f.RagioneSociale, PartitaIva = f.PartitaIva, CodiceFiscale = f.CodiceFiscale,
        CodiceSdi = f.CodiceSdi, Pec = f.Pec, Indirizzo = f.Indirizzo, Comune = f.Comune, Cap = f.Cap, Provincia = f.Provincia,
    };
}
