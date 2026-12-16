using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Incidenti;

public record FiltroElenco(int? StatoId, string? Q, string? AssegnatoA, string? Sort, int Page, int PageSize);
public record RigaElenco(Guid Id, string Ticket, string? Titolo, int StatoId, string Stato, DateTime CreatoIl, string Pagamento, string? Contratto,
    string Contatto, Guid ContattoId, string? Email, IReadOnlyList<Assegnatario> Assegnatari);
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
        var base0 = assegnato is null ? conQ : conQ.Where(i => i.Assegnatari.Any(a => a.Account.ToUpper() == assegnato));

        // Conteggi per le schede: stesso testo e assegnatario, ma senza il filtro di stato.
        var perStato = (await base0.GroupBy(i => i.StatoId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct))
            .OrderBy(g => g.Key).Select(g => new ConteggioStato(g.Key, g.N)).ToList();
        var mie = me is null ? 0 : await conQ.CountAsync(i => i.Assegnatari.Any(a => a.Account.ToUpper() == me), ct);

        var filtrate = f.StatoId is { } s ? base0.Where(i => i.StatoId == s) : base0;
        var total = await filtrate.CountAsync(ct);

        // Chiave per ordinare per assegnatario: il primo nome mostrato in ordine alfabetico (NomeVisualizzato, altrimenti l'account); null = nessuno.
        // MIN sopra una LEFT JOIN, non sopra una sottoquery: SQL Server non ammette aggregati su espressioni con sottoquery.
        var conNome = from i in filtrate
                      select new
                      {
                          I = i,
                          NomeUtente = (from a in i.Assegnatari
                                        join u in db.UtentiApp on a.Account.ToUpper() equals u.Account.ToUpper() into us
                                        from u in us.DefaultIfEmpty()
                                        select u != null && u.NomeVisualizzato != null ? u.NomeVisualizzato : a.Account).Min(),
                      };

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
                    ? conNome.OrderBy(x => x.NomeUtente == null).ThenByDescending(x => x.NomeUtente)
                    : conNome.OrderBy(x => x.NomeUtente == null).ThenBy(x => x.NomeUtente),
                "creatoIl" when !desc => conNome.OrderBy(x => x.I.CreatoIl),
                _ => conNome.OrderByDescending(x => x.I.CreatoIl),
            };
            ids = (await ordinato.ThenByDescending(x => x.I.CreatoIl).Skip((page - 1) * size).Take(size).Select(x => x.I.Id).ToListAsync(ct)).AsQueryable();
        }

        var idPagina = ids.ToList();
        var righe = await filtrate.Where(i => idPagina.Contains(i.Id)).Select(i => new
        {
            i.Id, i.Numero, i.TicketNumberCrm, i.Titolo, i.StatoId, Stato = i.Stato!.Nome, i.CreatoIl, i.StatoPagamento, i.Contratto, i.ContattoId,
            Contatto = ((i.Contatto!.Cognome ?? "") + " " + (i.Contatto.Nome ?? "")).Trim() + (i.Contatto.RagioneSociale != null ? " " + i.Contatto.RagioneSociale : ""),
            i.Contatto.Email,
        }).ToListAsync(ct);
        var assegnati = await db.IncidentAssegnatari.AsNoTracking().Where(a => idPagina.Contains(a.IncidentId)).ToListAsync(ct);
        var nomi = await NomiAsync(db, assegnati.Select(a => a.Account), ct);
        var perId = righe.ToDictionary(r => r.Id);
        var items = idPagina.Where(perId.ContainsKey).Select(id => perId[id]).Select(r => new RigaElenco(
            r.Id, r.TicketNumberCrm ?? $"CAS-{r.Numero:D5}", r.Titolo, r.StatoId, r.Stato, r.CreatoIl, r.StatoPagamento.ToString(), r.Contratto?.ToString(),
            r.Contatto, r.ContattoId, r.Email,
            assegnati.Where(a => a.IncidentId == r.Id).Select(a => new Assegnatario(a.Account, nomi(a.Account)))
                .OrderBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList())).ToList();

        return new RisultatoElenco(total, items, new ConteggiElenco(perStato.Sum(p => p.N), mie, perStato));
    }

    /// <summary>Persone che hanno almeno una pratica assegnata, per il filtro "Assegnata a".</summary>
    public static async Task<List<Assegnatario>> AssegnatariAsync(AssoAsteDbContext db, CancellationToken ct)
    {
        var account = await db.IncidentAssegnatari.AsNoTracking().Select(a => a.Account).Distinct().ToListAsync(ct);
        account = account.GroupBy(a => a.ToUpperInvariant()).Select(g => g.First()).ToList();
        var nomi = await NomiAsync(db, account, ct);
        return account.Select(a => new Assegnatario(a, nomi(a))).OrderBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Funzione account → nome mostrato (NomeVisualizzato di UtentiApp, altrimenti la parte dopo "\"), con una sola query.</summary>
    public static async Task<Func<string, string>> NomiAsync(AssoAsteDbContext db, IEnumerable<string> account, CancellationToken ct)
    {
        var chiavi = account.Select(a => a.ToUpper()).Distinct().ToList();
        var trovati = (await db.UtentiApp.AsNoTracking().Where(u => chiavi.Contains(u.Account.ToUpper()))
                .Select(u => new { u.Account, u.NomeVisualizzato }).ToListAsync(ct))
            .GroupBy(u => u.Account.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First().NomeVisualizzato);
        return a => AssegnazioneService.NomeMostrato(a, trovati.GetValueOrDefault(a.ToUpperInvariant()));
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
