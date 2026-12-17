using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Accessi;

public record PreautorizzaRequest(string Account, Guid[] RuoloIds);
public record RuoliUtenteRequest(Guid[] RuoloIds);
public record AttivoRequest(bool Attivo);

public static class AccessiEndpoints
{
    // Gruppo ed etichetta italiana di ogni permesso, per la UI di gestione ruoli.
    public static readonly (string Codice, string Gruppo, string Etichetta)[] Catalogo =
    [
        (Permessi.RicercheVisualizza, "Ricerche", "Visualizzare le ricerche salvate"),
        (Permessi.RicercheSimula, "Ricerche", "Simulare le ricerche salvate (esegue la ricerca su OpenCluster)"),
        (Permessi.RichiesteVisualizza, "Richieste", "Visualizzare le richieste"),
        (Permessi.RichiesteGestisci, "Richieste", "Gestire le richieste"),
        (Permessi.AccessiGestisci, "Accessi", "Gestire utenti e ruoli"),
        (Permessi.AccessiImpersona, "Accessi", "Visualizzare come un altro utente"),
        (Permessi.ModelliEmailGestisci, "Configurazione", "Gestire i modelli email"),
        (Permessi.ProdottiGestisci, "Configurazione", "Gestire il catalogo prodotti"),
        (Permessi.ImpostazioniGestisci, "Configurazione", "Gestire le impostazioni"),
        (Permessi.NotificheDestinatariGestisci, "Configurazione", "Gestire i destinatari delle notifiche allo staff"),
        (Permessi.ClientiVisualizza, "Clienti", "Vedere la scheda cliente"),
        (Permessi.ClientiModifica, "Clienti", "Modificare i dati del cliente"),
    ];

    // UltimoAccesso e' salvato in UTC ma datetime2 torna senza Kind: lo marco UTC cosi' il JSON ha la "Z" e il Client converte in ora locale.
    public static object MappaUtente(UtenteApp u) => new
    {
        u.Id, u.Account, u.NomeVisualizzato, u.Attivo,
        UltimoAccesso = u.UltimoAccesso is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : (DateTime?)null,
        ruoloIds = u.Ruoli.Select(r => r.RuoloId),
    };

    static string J<T>(IEnumerable<T>? v) => v is null ? "" : string.Join(",", v);

    static IResult Risposta(Esito e) => e.Codice switch
    {
        EsitoCodice.Ok => Results.Ok(new { id = e.Id }),
        EsitoCodice.NonValido => Results.BadRequest(new { message = e.Messaggio }),
        EsitoCodice.NonTrovato => Results.NotFound(new { message = e.Messaggio }),
        _ => Results.Json(new { message = e.Messaggio }, statusCode: StatusCodes.Status409Conflict),
    };

    // Traccia chi ha cambiato cosa (anche i rifiuti, per vedere i tentativi).
    static IResult Logga(HttpContext http, Esito e, string azione)
    {
        Log.Information("Accessi: {Chi} {Azione} -> {Codice}", http.User.NomeAttore(), azione, e.Codice);
        return Risposta(e);
    }

    public static void MapAccessi(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/accessi").RequireAuthorization(Permessi.AccessiGestisci);

        g.MapGet("/permessi", () => Results.Ok(Catalogo.Select(p => new { codice = p.Codice, gruppo = p.Gruppo, etichetta = p.Etichetta })));

        g.MapGet("/utenti", async (AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok((await db.UtentiApp.AsNoTracking().Include(u => u.Ruoli).OrderBy(u => u.Account).ToListAsync(ct)).Select(MappaUtente)));

        g.MapPost("/utenti", async (PreautorizzaRequest r, GestioneAccessi svc, HttpContext http) =>
            Logga(http, await svc.PreautorizzaAsync(r.Account, r.RuoloIds), $"preautorizza account {r.Account}"));

        g.MapPut("/utenti/{id:guid}/ruoli", async (Guid id, RuoliUtenteRequest r, GestioneAccessi svc, HttpContext http) =>
            Logga(http, await svc.ImpostaRuoliAsync(id, r.RuoloIds), $"imposta ruoli utente {id}: {J(r.RuoloIds)}"));

        g.MapPut("/utenti/{id:guid}/attivo", async (Guid id, AttivoRequest r, GestioneAccessi svc, HttpContext http) =>
            Logga(http, await svc.ImpostaAttivoAsync(id, r.Attivo), $"imposta attivo={r.Attivo} utente {id}"));

        g.MapGet("/ruoli", async (AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Ruoli.AsNoTracking().OrderBy(r => r.Nome)
                .Select(r => new { r.Id, r.Nome, r.Descrizione, r.Sistema, permessi = r.Permessi.Select(p => p.Permesso) })
                .ToListAsync(ct)));

        g.MapPost("/ruoli", async (RuoloRequest r, GestioneAccessi svc, HttpContext http) =>
            Logga(http, await svc.CreaRuoloAsync(r), $"crea ruolo {r.Nome} [{J(r.Permessi)}]"));

        g.MapPut("/ruoli/{id:guid}", async (Guid id, RuoloRequest r, GestioneAccessi svc, HttpContext http) =>
            Logga(http, await svc.ModificaRuoloAsync(id, r), $"modifica ruolo {id} -> {r.Nome} [{J(r.Permessi)}]"));

        g.MapDelete("/ruoli/{id:guid}", async (Guid id, GestioneAccessi svc, HttpContext http) =>
            Logga(http, await svc.EliminaRuoloAsync(id), $"elimina ruolo {id}"));
    }
}
