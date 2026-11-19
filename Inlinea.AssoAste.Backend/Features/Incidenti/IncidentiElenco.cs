using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Incidenti;

public record FiltroElenco(int? StatoId, string? Q, string? AssegnatoA, string? Sort, int Page, int PageSize);
public record RigaElenco(Guid Id, string Ticket, string? Titolo, int StatoId, string Stato, DateTime CreatoIl, string Pagamento, string? Contratto,
    string Contatto, Guid ContattoId, string? Email, string? AssegnatoA, string? AssegnatoNome);
public record ConteggioStato(int StatoId, int N);
public record ConteggiElenco(int Tutte, int Mie, IReadOnlyList<ConteggioStato> PerStato);
public record RisultatoElenco(int Total, IReadOnlyList<RigaElenco> Items, ConteggiElenco Conteggi);
public record Assegnatario(string Account, string Nome);

/// <summary>Elenco richieste del back-office: filtri, ordinamento lato server, conteggi per le schede.</summary>
public static class IncidentiElenco
{
    /// <param name="accountCorrente">account dello staff che chiede (per assegnatoA=me e il conteggio "Le mie"); null = nessuno.</param>
    public static async Task<RisultatoElenco> ElencoAsync(AssoAsteDbContext db, FiltroElenco f, string? accountCorrente, CancellationToken ct)
    {
        var size = Math.Clamp(f.PageSize, 1, 100);
        var page = Math.Max(1, f.Page);
        var me = accountCorrente?.ToUpper();

        var conQ = ConTesto(db.Incidenti.AsNoTracking(), f.Q);
        var assegnato = f.AssegnatoA == "me" ? me ?? "\0nessuno" : f.AssegnatoA?.ToUpper(); // "me" senza utente: nessuna pratica
        var base0 = assegnato is null ? conQ : conQ.Where(i => i.AssegnatoA != null && i.AssegnatoA.ToUpper() == assegnato);

        // Conteggi per le schede: stesso testo e assegnatario, ma senza il filtro di stato.
        var perStato = (await base0.GroupBy(i => i.StatoId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct))
            .OrderBy(g => g.Key).Select(g => new ConteggioStato(g.Key, g.N)).ToList();
        var mie = me is null ? 0 : await conQ.CountAsync(i => i.AssegnatoA != null && i.AssegnatoA.ToUpper() == me, ct);

        var filtrate = f.StatoId is { } s ? base0.Where(i => i.StatoId == s) : base0;
        var total = await filtrate.CountAsync(ct);

        var conNome = from i in filtrate
                      join u in db.UtentiApp on i.AssegnatoA!.ToUpper() equals u.Account.ToUpper() into us
                      from u in us.DefaultIfEmpty()
                      select new { I = i, NomeUtente = u != null ? u.NomeVisualizzato : null };

        var sort = f.Sort?.Trim() ?? "";
        var desc = sort.StartsWith('-');
        var campo = sort.TrimStart('-');

        IQueryable<Guid> ids;
        if (campo == "numero")
        {
            // shortcut: il numero mostrato (ticket CRM o CAS-NNNNN) si ordina in memoria su tutte le righe filtrate; ok fino a qualche migliaio di pratiche, oltre serve una colonna calcolata.
            var chiavi = await filtrate.Select(i => new { i.Id, i.TicketNumberCrm, i.Numero }).ToListAsync(ct);
            var ordinate = chiavi.Select(k => (k.Id, T: k.TicketNumberCrm ?? $"CAS-{k.Numero:D5}"));
            ordinate = desc ? ordinate.OrderByDescending(k => k.T, StringComparer.Ordinal) : ordinate.OrderBy(k => k.T, StringComparer.Ordinal);
            ids = ordinate.Skip((page - 1) * size).Take(size).Select(k => k.Id).AsQueryable();
        }
        else
        {
            var ordinato = campo switch
            {
                "cliente" => Dir(conNome, x => ((x.I.Contatto!.Cognome ?? "") + " " + (x.I.Contatto.Nome ?? "")).Trim() + " " + (x.I.Contatto.RagioneSociale ?? ""), desc),
                "stato" => Dir(conNome, x => x.I.StatoId, desc),
                // i non assegnati in fondo in entrambi i versi; nome mostrato = NomeVisualizzato, altrimenti l'account
                "assegnato" => desc
                    ? conNome.OrderBy(x => x.I.AssegnatoA == null).ThenByDescending(x => x.NomeUtente ?? x.I.AssegnatoA)
                    : conNome.OrderBy(x => x.I.AssegnatoA == null).ThenBy(x => x.NomeUtente ?? x.I.AssegnatoA),
                "creatoIl" when !desc => conNome.OrderBy(x => x.I.CreatoIl),
                _ => conNome.OrderByDescending(x => x.I.CreatoIl),
            };
            ids = (await ordinato.ThenByDescending(x => x.I.CreatoIl).Skip((page - 1) * size).Take(size).Select(x => x.I.Id).ToListAsync(ct)).AsQueryable();
        }

        var idPagina = ids.ToList();
        var righe = await conNome.Where(x => idPagina.Contains(x.I.Id)).Select(x => new
        {
            x.I.Id, x.I.Numero, x.I.TicketNumberCrm, x.I.Titolo, x.I.StatoId, Stato = x.I.Stato!.Nome, x.I.CreatoIl, x.I.StatoPagamento, x.I.Contratto, x.I.ContattoId,
            Contatto = ((x.I.Contatto!.Cognome ?? "") + " " + (x.I.Contatto.Nome ?? "")).Trim() + (x.I.Contatto.RagioneSociale != null ? " " + x.I.Contatto.RagioneSociale : ""),
            x.I.Contatto.Email, x.I.AssegnatoA, x.NomeUtente,
        }).ToListAsync(ct);
        var perId = righe.ToDictionary(r => r.Id);
        var items = idPagina.Where(perId.ContainsKey).Select(id => perId[id]).Select(r => new RigaElenco(
            // datetime2 torna senza Kind: è UTC (DateTime.UtcNow alla creazione), va dichiarato perché il JSON abbia la "Z"
            r.Id, r.TicketNumberCrm ?? $"CAS-{r.Numero:D5}", r.Titolo, r.StatoId, r.Stato, DateTime.SpecifyKind(r.CreatoIl, DateTimeKind.Utc), r.StatoPagamento.ToString(), r.Contratto?.ToString(),
            r.Contatto, r.ContattoId, r.Email, r.AssegnatoA, r.AssegnatoA is null ? null : AssegnazioneService.NomeMostrato(r.AssegnatoA, r.NomeUtente))).ToList();

        return new RisultatoElenco(total, items, new ConteggiElenco(perStato.Sum(p => p.N), mie, perStato));
    }

    /// <summary>Persone che hanno almeno una pratica assegnata, per il filtro "Assegnata a".</summary>
    public static async Task<List<Assegnatario>> AssegnatariAsync(AssoAsteDbContext db, CancellationToken ct)
    {
        var account = await db.Incidenti.AsNoTracking().Where(i => i.AssegnatoA != null).Select(i => i.AssegnatoA!).Distinct().ToListAsync(ct);
        var nomi = await db.UtentiApp.AsNoTracking().Select(u => new { u.Account, u.NomeVisualizzato }).ToListAsync(ct);
        return account
            .GroupBy(a => a.ToUpperInvariant()).Select(g => g.First())
            .Select(a => new Assegnatario(a, AssegnazioneService.NomeMostrato(a, nomi.FirstOrDefault(n => n.Account.Equals(a, StringComparison.OrdinalIgnoreCase))?.NomeVisualizzato)))
            .OrderBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static IQueryable<Incident> ConTesto(IQueryable<Incident> q, string? testo)
    {
        if (string.IsNullOrWhiteSpace(testo)) return q;
        var t = testo.Trim();
        return q.Where(i => (i.Titolo != null && i.Titolo.Contains(t)) || (i.TicketNumberCrm != null && i.TicketNumberCrm.Contains(t))
            || (i.Contatto!.Email != null && i.Contatto.Email.Contains(t)) || (i.Contatto.Cognome != null && i.Contatto.Cognome.Contains(t))
            || (i.Contatto.RagioneSociale != null && i.Contatto.RagioneSociale.Contains(t)) || i.Numero.ToString() == t);
    }

    static IOrderedQueryable<T> Dir<T, K>(IQueryable<T> q, System.Linq.Expressions.Expression<Func<T, K>> chiave, bool desc) =>
        desc ? q.OrderByDescending(chiave) : q.OrderBy(chiave);
}
