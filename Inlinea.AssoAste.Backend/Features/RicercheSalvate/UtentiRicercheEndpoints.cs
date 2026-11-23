using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.RicercheSalvate;

public record UtenteRicercheItem(int IdAnagrafica, string? Nome, string? Cognome, string? Email, string? Telefono, int NumeroRicerche, DateTime? UltimaVisualizzazione, bool Attivo);
public record UtentiRicercheRisultato(int Total, IReadOnlyList<UtenteRicercheItem> Items);

// Elenco utenti con ricerche salvate (tabelle legacy, sola lettura) e scheda per utente.
public static class UtentiRicerche
{
    public static int LimitaPageSize(int? pageSize) => Math.Clamp(pageSize ?? 25, 1, 100);

    // UNICO punto con SQL grezzo: filtra le ricerche per comune / tipologia / fascia prezzo sul JSON jsonParameters.
    // NON ESEGUITO A RUNTIME (InMemory non lo supporta) ne' verificato sul DB: colonne ricavate da LegacyEntities.cs,
    // campi JSON da BL/PreferenzeParameters (comune, tipologieId, categoriaId, prezzoDa, prezzoA). Richiede livello 130+.
    // Tipologia: solo $.tipologieId (id idCategoriaBene, quelli che invia il Client). NON $.categoriaId: e' un altro spazio di id
    // (es. 18 = Appartamento come idCategoriaBene, ma categoriaId 18 = "Cessione e Affitto D'Azienda") e darebbe falsi positivi.
    // Fascia prezzo = sovrapposizione con [prezzoDa, prezzoA] della ricerca (estremo assente = aperto).
    // CASE annidato: ISJSON protegge JSON_VALUE/OPENJSON da JSON invalido (l'ordine di valutazione di AND non e' garantito).
    public static IQueryable<RicercaSalvataLegacy> RicercheFiltrate(AssoAsteDbContext db, string? comune, int? tipologia, decimal? prezzoMin, decimal? prezzoMax)
    {
        comune = string.IsNullOrWhiteSpace(comune) ? null : comune.Trim();
        if (comune is null && tipologia is null && prezzoMin is null && prezzoMax is null) return db.RicercheLegacy.AsNoTracking();
        return db.RicercheLegacy.FromSql($"""
            SELECT * FROM dbo.AnagraficaRicercaSalvata
            WHERE CASE WHEN ISJSON(jsonParameters) = 1 THEN
              CASE WHEN (CAST({comune} AS nvarchar(200)) IS NULL OR JSON_VALUE(jsonParameters, '$.comune') = CAST({comune} AS nvarchar(200)))
               AND (CAST({tipologia} AS int) IS NULL
                    OR EXISTS (SELECT 1 FROM OPENJSON(jsonParameters, '$.tipologieId') WHERE TRY_CAST([value] AS int) = CAST({tipologia} AS int)))
               AND (CAST({prezzoMin} AS decimal(18,2)) IS NULL
                    OR TRY_CAST(JSON_VALUE(jsonParameters, '$.prezzoA') AS decimal(18,2)) IS NULL
                    OR TRY_CAST(JSON_VALUE(jsonParameters, '$.prezzoA') AS decimal(18,2)) >= CAST({prezzoMin} AS decimal(18,2)))
               AND (CAST({prezzoMax} AS decimal(18,2)) IS NULL
                    OR TRY_CAST(JSON_VALUE(jsonParameters, '$.prezzoDa') AS decimal(18,2)) IS NULL
                    OR TRY_CAST(JSON_VALUE(jsonParameters, '$.prezzoDa') AS decimal(18,2)) <= CAST({prezzoMax} AS decimal(18,2)))
              THEN 1 ELSE 0 END
            ELSE 0 END = 1
            """).AsNoTracking();
    }

    // Cellulare, altrimenti telefono, del primo contatto (ordine per Id: deterministico).
    static string? ScegliTelefono(string? cellulare, string? telefono) =>
        !string.IsNullOrWhiteSpace(cellulare) ? cellulare : !string.IsNullOrWhiteSpace(telefono) ? telefono : null;

    static async Task<Dictionary<Guid, string?>> TelefoniAsync(AssoAsteDbContext db, List<Guid> globalIds, CancellationToken ct)
    {
        var contatti = await db.Contatti.AsNoTracking().Where(c => c.AnagraficaGlobalId != null && globalIds.Contains(c.AnagraficaGlobalId.Value))
            .OrderBy(c => c.Id).Select(c => new { GlobalId = c.AnagraficaGlobalId!.Value, c.Cellulare, c.Telefono }).ToListAsync(ct);
        return contatti.GroupBy(c => c.GlobalId).ToDictionary(g => g.Key, g => ScegliTelefono(g.First().Cellulare, g.First().Telefono));
    }

    // sort: ultimaVisualizzazione (predefinito, decrescente) | cognome | numeroRicerche; prefisso "-" = decrescente.
    // soloConRicerche: con filtri sulle ricerche (comune, tipologia, prezzo) restano solo gli utenti con ricerche corrispondenti;
    // senza, l'elenco comprende tutti gli utenti registrati (anche non attivati), con 0 ricerche se non ne hanno.
    public static async Task<UtentiRicercheRisultato> ElencoAsync(AssoAsteDbContext db, IQueryable<RicercaSalvataLegacy> filtrate, bool soloConRicerche,
        string? q, int? page, int? pageSize, string? sort, CancellationToken ct)
    {
        var size = LimitaPageSize(pageSize);
        var ids = filtrate.Select(r => r.IdAnagrafica);
        var stat = db.RicercheLegacy.AsNoTracking().Where(r => ids.Contains(r.IdAnagrafica)).GroupBy(r => r.IdAnagrafica)
            .Select(g => new { Id = g.Key, N = g.Count(), Ultima = (DateTime?)g.Max(r => r.DataUltimaVisualizzazione ?? r.DataInserimento) });
        var query = soloConRicerche
            ? from a in db.AnagraficheLegacy.AsNoTracking()
              join s in stat on a.Id equals s.Id
              select new { a, s.N, s.Ultima }
            : from a in db.AnagraficheLegacy.AsNoTracking()
              join s in stat on a.Id equals s.Id into gs
              from s in gs.DefaultIfEmpty()
              select new { a, N = (int?)s!.N ?? 0, Ultima = (DateTime?)s!.Ultima };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            // Telefono: confronto senza spazi/trattini/punti/slash/+ (testo e valori DB), solo da 3 caratteri in su per non matchare tutto.
            // Any su Contatto (non join): nessuna riga duplicata; senza GlobalId/Contatto resta valido il match su nome/email.
            var d = new string(t.Where(ch => ch is not (' ' or '-' or '.' or '/' or '+')).ToArray());
            if (d.Length >= 3)
                query = query.Where(x => (x.a.Nome != null && x.a.Nome.Contains(t)) || (x.a.Cognome != null && x.a.Cognome.Contains(t)) || (x.a.Email != null && x.a.Email.Contains(t))
                    || (x.a.GlobalId != null && db.Contatti.Any(c => c.AnagraficaGlobalId == x.a.GlobalId
                        && ((c.Cellulare != null && c.Cellulare.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").Replace("+", "").Contains(d))
                         || (c.Telefono != null && c.Telefono.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("/", "").Replace("+", "").Contains(d))))));
            else
                query = query.Where(x => (x.a.Nome != null && x.a.Nome.Contains(t)) || (x.a.Cognome != null && x.a.Cognome.Contains(t)) || (x.a.Email != null && x.a.Email.Contains(t)));
        }

        var s0 = string.IsNullOrWhiteSpace(sort) ? "-ultimaVisualizzazione" : sort.Trim();
        var desc = s0.StartsWith('-');
        var ordinata = s0.TrimStart('-').ToLowerInvariant() switch
        {
            "cognome" => desc ? query.OrderByDescending(x => x.a.Cognome).ThenByDescending(x => x.a.Nome) : query.OrderBy(x => x.a.Cognome).ThenBy(x => x.a.Nome),
            "numeroricerche" => desc ? query.OrderByDescending(x => x.N) : query.OrderBy(x => x.N),
            _ => desc ? query.OrderByDescending(x => x.Ultima) : query.OrderBy(x => x.Ultima),
        };

        var total = await query.CountAsync(ct);
        // pagina massima 100000: (page-1)*size in int non deve andare in overflow (OFFSET negativo = 500)
        var righe = await ordinata.ThenBy(x => x.a.Id).Skip((Math.Clamp(page ?? 1, 1, 100000) - 1) * size).Take(size).ToListAsync(ct);
        var tel = await TelefoniAsync(db, righe.Where(r => r.a.GlobalId != null).Select(r => r.a.GlobalId!.Value).ToList(), ct);
        return new(total, righe.Select(r => new UtenteRicercheItem(r.a.Id, r.a.Nome, r.a.Cognome, r.a.Email,
            r.a.GlobalId is { } g && tel.TryGetValue(g, out var tf) ? tf : null, r.N, r.Ultima, r.a.Attivo == true)).ToList());
    }

    /// <summary>Lo staff fa arrivare al cliente l'email "imposta una nuova password" del sito (stesso invio, stessi limiti per indirizzo).</summary>
    public static async Task<IResult> ResetPasswordAsync(int idAnagrafica, AssoAsteDbContext db, AccountSitoService account, CancellationToken ct)
    {
        var a = await db.AnagraficheLegacy.AsNoTracking().FirstOrDefaultAsync(x => x.Id == idAnagrafica, ct);
        if (a is null) return TypedResults.NotFound(new MessaggioErrore("Utente non trovato."));
        if (string.IsNullOrWhiteSpace(a.Email)) return TypedResults.BadRequest(new MessaggioErrore("L'utente non ha un indirizzo email."));
        // L'invio ritrova l'utente per email (come il "password dimenticata" del sito): si manda solo se arriva proprio a questa riga,
        // altrimenti con dati legacy duplicati o sporchi il link andrebbe a un altro account o non partirebbe.
        var trovato = await AccountSitoService.Trova(db, a.Email.Trim().ToLowerInvariant(), ct);
        if (trovato?.Id != idAnagrafica)
            return TypedResults.Conflict(new MessaggioErrore(trovato is null
                ? "Reset non inviato: l'indirizzo email registrato per questo utente contiene spazi o caratteri non validi e va corretto."
                : $"Reset non inviato: l'indirizzo email è usato anche dall'utente {trovato.Id}, che riceverebbe il link al suo posto."));
        await account.RichiediReset(a.Email, ct);
        return TypedResults.NoContent();
    }

    public static async Task<IResult> SchedaAsync(int idAnagrafica, AssoAsteDbContext db, CancellationToken ct)
    {
        var a = await db.AnagraficheLegacy.AsNoTracking().FirstOrDefaultAsync(x => x.Id == idAnagrafica, ct);
        if (a is null) return Results.NotFound(new { message = "Utente non trovato" });
        var telefono = a.GlobalId is { } g ? (await TelefoniAsync(db, [g], ct)).GetValueOrDefault(g) : null;
        var ricerche = await db.RicercheLegacy.AsNoTracking().Where(r => r.IdAnagrafica == idAnagrafica)
            .OrderByDescending(r => r.DataUltimaVisualizzazione ?? r.DataInserimento).ToListAsync(ct);
        return Results.Ok(new
        {
            idAnagrafica = a.Id, a.Nome, a.Cognome, a.Email, telefono, a.CodiceFiscale, a.Username, a.Attivo,
            dataCreazione = a.DataCreazione,
            ricerche = ricerche.Select(r => new
            {
                id = r.IdRicercaSalvata, r.Descrizione, r.DataInserimento,
                ultimaVisualizzazione = r.DataUltimaVisualizzazione ?? r.DataInserimento,
                r.NotificheMail, parametri = TraduttoreParametri.Traduci(r.JsonParameters),
            }),
        });
    }

    public static void MapUtentiRicerche(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/ricerche-salvate/utenti").RequireAuthorization(Permessi.RicercheVisualizza);

        g.MapGet("/", async (string? q, string? comune, int? tipologia, decimal? prezzoMin, decimal? prezzoMax,
                int? page, int? pageSize, string? sort, AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok(await ElencoAsync(db, RicercheFiltrate(db, comune, tipologia, prezzoMin, prezzoMax),
                !string.IsNullOrWhiteSpace(comune) || tipologia is not null || prezzoMin is not null || prezzoMax is not null, q, page, pageSize, sort, ct)));

        g.MapPost("/{idAnagrafica:int}/reset-password", (int idAnagrafica, HttpContext http, AssoAsteDbContext db, AccountSitoService account, CancellationToken ct) =>
        {
            Log.Information("Reset password richiesto da {Utente} per {IdAnagrafica}", http.User.NomeAttore(), idAnagrafica);
            return ResetPasswordAsync(idAnagrafica, db, account, ct);
        }).RequireAuthorization(Permessi.ClientiModifica);

        g.MapGet("/{idAnagrafica:int}", (int idAnagrafica, HttpContext http, AssoAsteDbContext db, CancellationToken ct) =>
        {
            Log.Information("Scheda ricerche aperta da {Utente} per {IdAnagrafica}", http.User.NomeAttore(), idAnagrafica);
            return SchedaAsync(idAnagrafica, db, ct);
        });
    }
}
