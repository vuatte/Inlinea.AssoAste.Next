using System.Globalization;
using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

public record NuovaRigaRequest(Guid ProdottoId);
/// <param name="Sconto">Percentuale 0-100.</param>
public record RigaRequest(decimal Prezzo, decimal Sconto);
/// <param name="Sconto">Euro, IVA esclusa.</param>
public record ScontoRequest(decimal Sconto);

// Prodotti e sconti di una richiesta, modificati dallo staff (es. prezzo concordato con il cliente). Si può sempre, anche dopo
// firma e pagamento: la timeline registra il totale prima e dopo e avvisa se contratto o pagamento riportano quello vecchio.
public partial class ContrattoService
{
    static readonly CultureInfo ItIt = CultureInfo.GetCultureInfo("it-IT");
    static string Perc(decimal v) => v.ToString("0.##", ItIt) + "%";

    public async Task AggiungiRiga(Guid id, Guid prodottoId, string autore, string? account, CancellationToken ct)
    {
        var p = await db.Prodotti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == prodottoId && x.Attivo && !x.BolloDigitale, ct)
            ?? throw new ContrattoNonValidoException("Prodotto non trovato o non attivo.");
        // Come nell'acquisto: il Bollo lo aggiunge il Backend se il prodotto lo richiede e la richiesta non lo ha già.
        var bollo = p.RichiedeBollo
            ? await db.Prodotti.AsNoTracking().FirstOrDefaultAsync(x => x.BolloDigitale && x.Attivo, ct)
                ?? throw new InvalidOperationException("Prodotto Bollo Digitale non configurato.")
            : null;
        await ModificaRighe(id, autore, account, i =>
        {
            var nuovi = bollo is not null && !i.Righe.Any(r => r.ProdottoId == bollo.Id) ? new[] { p, bollo } : [p];
            foreach (var x in nuovi)
                db.IncidentRighe.Add(new IncidentRiga { IncidentId = i.Id, ProdottoId = x.Id, Nome = x.Nome, Prezzo = x.Prezzo, AliquotaIva = x.AliquotaIva });
            return string.Join("\n", nuovi.Select(x => $"Aggiunto «{x.Nome}» ({ModelloContratto.Euro(x.Prezzo)})"));
        }, ct);
    }

    public Task RimuoviRiga(Guid id, Guid rigaId, string autore, string? account, CancellationToken ct) =>
        ModificaRighe(id, autore, account, i =>
        {
            var r = Riga(i, rigaId);
            i.Righe.Remove(r);
            db.IncidentRighe.Remove(r);
            return $"Rimosso «{r.Nome}»";
        }, ct);

    public Task ModificaRiga(Guid id, Guid rigaId, decimal prezzo, decimal sconto, string autore, string? account, CancellationToken ct)
    {
        if (prezzo < 0) throw new ContrattoNonValidoException("Il prezzo non può essere negativo.");
        if (sconto is < 0 or > 100) throw new ContrattoNonValidoException("Lo sconto deve essere tra 0 e 100%.");
        prezzo = Math.Round(prezzo, 2, MidpointRounding.AwayFromZero);
        sconto = Math.Round(sconto, 2, MidpointRounding.AwayFromZero);
        return ModificaRighe(id, autore, account, i =>
        {
            var r = Riga(i, rigaId);
            var modifiche = new List<string>();
            if (r.Prezzo != prezzo) modifiche.Add($"prezzo {ModelloContratto.Euro(r.Prezzo)} → {ModelloContratto.Euro(prezzo)}");
            if (r.Sconto != sconto) modifiche.Add($"sconto {Perc(r.Sconto)} → {Perc(sconto)}");
            (r.Prezzo, r.Sconto) = (prezzo, sconto);
            return modifiche.Count == 0 ? null : $"«{r.Nome}»: {string.Join(", ", modifiche)}";
        }, ct);
    }

    public Task ImpostaSconto(Guid id, decimal sconto, string autore, string? account, CancellationToken ct)
    {
        if (sconto < 0) throw new ContrattoNonValidoException("Lo sconto non può essere negativo.");
        sconto = Math.Round(sconto, 2, MidpointRounding.AwayFromZero);
        return ModificaRighe(id, autore, account, i =>
        {
            if (i.Sconto == sconto) return null;
            var testo = $"Sconto sulla richiesta: {ModelloContratto.Euro(i.Sconto)} → {ModelloContratto.Euro(sconto)}";
            i.Sconto = sconto;
            return testo;
        }, ct);
    }

    static IncidentRiga Riga(Incident i, Guid rigaId) =>
        i.Righe.FirstOrDefault(r => r.Id == rigaId) ?? throw new KeyNotFoundException($"Riga {rigaId} non trovata nella richiesta.");

    /// <param name="modifica">Applica la modifica e la descrive per la timeline; null = nulla da cambiare.</param>
    async Task ModificaRighe(Guid id, string autore, string? account, Func<Incident, string?> modifica, CancellationToken ct)
    {
        var i = await db.Incidenti.Include(x => x.Righe).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new KeyNotFoundException($"Richiesta {id} non trovata.");
        var prima = Calcola(i).Totale;
        if (modifica(i) is not { } descrizione) return;
        if (i.Sconto > Calcola(i.Righe).Imponibile)
            throw new ContrattoNonValidoException("Lo sconto sulla richiesta supera l'imponibile dei prodotti: ridurlo prima.");
        var dopo = Calcola(i).Totale;

        var nota = $"{descrizione}\nTotale: {ModelloContratto.Euro(prima)} → {ModelloContratto.Euro(dopo)}";
        if (prima != dopo)
        {
            if (i.StatoPagamento == StatoPagamento.Pagato) nota += "\nAttenzione: la richiesta risulta già pagata con il totale precedente.";
            if (i.Contratto == StatoContratto.Firmato) nota += "\nAttenzione: il contratto firmato riporta il totale precedente.";
            else if (i.Contratto == StatoContratto.Inviato) nota += "\nIl contratto inviato riporta il totale precedente: va reinviato.";
            await ScadiSessioneAperta(i, ct); // la pagina Stripe aperta chiederebbe il vecchio importo; il link ne crea una nuova
        }
        i.AggiornatoIl = DateTime.UtcNow;
        Registra(i, "Prodotti della richiesta modificati", nota, autore);
        if (account is not null) await assegnazione.AssegnaSeLibera(i, account, ct);
        await db.SaveChangesAsync(ct);
    }
}
