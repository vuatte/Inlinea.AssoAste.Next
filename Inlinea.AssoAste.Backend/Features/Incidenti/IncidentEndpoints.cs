using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Incidenti;

public record EventoRequest(string Evento, string? Motivo = null);
public record ForzaRequest(int StatoId, string Motivo);
public record AssegnatarioRequest(string? Account);

public static class IncidentEndpoints
{
    /// <summary>Null se l'allegato non esiste, è di un'altra richiesta o il file manca nello storage.</summary>
    public static async Task<Email.AllegatoAperto?> ApriAllegato(AssoAsteDbContext db, Storage.IAllegatoStorage storage, Guid incidentId, Guid allegatoId, CancellationToken ct)
    {
        var a = await db.AttivitaAllegati.AsNoTracking()
            .Where(x => x.Id == allegatoId && db.Attivita.Any(t => t.Id == x.AttivitaId && t.IncidentId == incidentId))
            .FirstOrDefaultAsync(ct);
        if (a is null) return null;
        try { return new Email.AllegatoAperto(storage.Apri(a.Percorso), a.NomeFile, a.Mime); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    public static void MapIncidenti(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/incidenti").RequireAuthorization()
            .WithMetadata(new Security.ServiceResource("incidenti")).AddEndpointFilter<Security.ServiceTokenFilter>();

        g.MapGet("/stati", async (AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Stati.OrderBy(s => s.Id).Select(s => new { s.Id, s.Codice, s.Nome, s.Finale }).ToListAsync(ct)));

        // Elenco per il Client: filtri (stato, testo, assegnatario; "me" = utente corrente), ordinamento e paginazione lato server, conteggi per le schede.
        g.MapGet("/", async (int? statoId, string? q, string? assegnatoA, string? sort, int? page, int? pageSize, ClaimsPrincipal u, AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok(await IncidentiElenco.ElencoAsync(db, new FiltroElenco(statoId, q, assegnatoA, sort, page ?? 1, pageSize ?? 25), AssegnazioneService.AccountStaff(u), ct)));

        g.MapGet("/assegnatari", async (AssoAsteDbContext db, CancellationToken ct) => Results.Ok(await IncidentiElenco.AssegnatariAsync(db, ct)));

        // Dettaglio con le azioni staff disponibili dallo stato attuale.
        g.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
        {
            var i = await db.Incidenti.AsNoTracking().Include(x => x.Contatto).Include(x => x.Stato).Include(x => x.Righe).Include(x => x.Assegnatari)
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (i is null) return Results.NotFound();
            var azioni = await db.Transizioni.Where(t => t.DaStatoId == i.StatoId && !t.Automatica).Select(t => t.Evento).ToListAsync(ct);
            var nomi = await IncidentiElenco.NomiAsync(db, i.Assegnatari.Select(a => a.Account), ct);
            var tribunale = i.TribunaleId is { } tid
                ? await db.TribunaliLegacy.AsNoTracking().Where(x => x.TribunaleId == tid).Select(x => x.Nome).FirstOrDefaultAsync(ct) : null;
            var t = Contratto.ContrattoService.Calcola(i);
            return Results.Ok(new
            {
                i.Id, Ticket = Richieste.RichiesteContract.TicketNumber(i), i.Titolo, i.Descrizione, i.StatoId, Stato = i.Stato!.Nome, i.CreatoIl,
                Pagamento = i.StatoPagamento.ToString(), PreferenzaPagamento = i.PreferenzaPagamento?.ToString(), MetodoPagamento = i.MetodoPagamento?.ToString(),
                Contratto = i.Contratto?.ToString(), NotificaPostFirma = i.NotificaPostFirma?.ToString(),
                Tribunale = tribunale, i.NumeroProcedura, i.AnnoProcedura, i.Lotto, i.IdAsta, i.TerminePresentazioneOfferte,
                Contatto = new { i.Contatto!.Id, i.Contatto.Nome, i.Contatto.Cognome, i.Contatto.RagioneSociale, i.Contatto.Email, i.Contatto.Cellulare, i.Contatto.Pec },
                Righe = i.Righe.OrderByDescending(r => r.Prezzo).Select(r => new { r.Id, r.Nome, r.Prezzo, r.AliquotaIva, r.Sconto, r.Quantita, Importo = Contratto.ContrattoService.Netto(r) }),
                // Totali calcolati qui, come per contratto e Stripe: il Client non ripete il calcolo.
                Totali = new { t.Imponibile, t.Sconto, t.Iva, t.Totale },
                Azioni = azioni,
                Assegnatari = i.Assegnatari.Select(a => new { a.Account, Nome = nomi(a.Account), a.AssegnatoIl })
                    .OrderBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase),
            });
        });

        g.MapGet("/{id:guid}/timeline", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await db.Incidenti.AnyAsync(i => i.Id == id, ct)
                ? Results.Ok(await db.Attivita.Where(a => a.IncidentId == id).OrderByDescending(a => a.Data)
                    .Select(a => new
                    {
                        a.Id, a.Tipo, a.Direzione, a.Autore, a.Data, a.Oggetto, a.Corpo, a.Origine,
                        Allegati = a.Allegati.OrderBy(x => x.NomeFile).Select(x => new { x.Id, x.NomeFile, x.Mime, x.Dimensione }).ToList(),
                    }).ToListAsync(ct))
                : Results.NotFound());

        // Allegato di un'attività in timeline (es. il PDF del contratto inviato), solo se appartiene a questa richiesta.
        g.MapGet("/{id:guid}/allegati/{allegatoId:guid}", async (Guid id, Guid allegatoId, AssoAsteDbContext db, Storage.IAllegatoStorage storage, CancellationToken ct) =>
            await ApriAllegato(db, storage, id, allegatoId, ct) is { } a
                ? Results.File(a.Stream, a.Mime ?? "application/octet-stream", a.NomeFile)
                : Results.NotFound(new { message = "Allegato non trovato." }));

        // Ogni azione dello staff su una pratica di nessuno la assegna a chi agisce (AssegnazioneService.AssegnaSeLibera prima del SaveChanges).
        // multipart: testo e/o un file allegato.
        g.MapPost("/{id:guid}/note", AggiungiNota).DisableAntiforgery();

        // Evento dello staff (es. LavorazioneIniziata, Completata, Annullata).
        g.MapPost("/{id:guid}/stato", (Guid id, EventoRequest r, ClaimsPrincipal u, IncidentStateService s, CancellationToken ct) =>
            Esegui(async () => Results.Ok(new { stato = (await s.Applica(id, r.Evento, u.Identity?.Name ?? "staff", manuale: true, motivo: r.Motivo, ct: ct, assegnaA: AssegnazioneService.AccountStaff(u))).Codice })));

        g.MapPost("/{id:guid}/stato/forza", (Guid id, ForzaRequest r, ClaimsPrincipal u, IncidentStateService s, CancellationToken ct) =>
            Esegui(async () => Results.Ok(new { stato = (await s.Forza(id, r.StatoId, r.Motivo, u.Identity?.Name ?? "staff", ct, assegnaA: AssegnazioneService.AccountStaff(u))).Codice })));

        // "Prendo in carico": aggiunge chi la chiede agli assegnatari, senza togliere gli altri. Idempotente se c'è già.
        g.MapPost("/{id:guid}/presa-in-carico", async (Guid id, ClaimsPrincipal u, AssoAsteDbContext db, AssegnazioneService assegnazione, CancellationToken ct) =>
        {
            if (AssegnazioneService.AccountStaff(u) is not { } account) return Results.StatusCode(StatusCodes.Status403Forbidden);
            var incident = await db.Incidenti.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (incident is null) return Results.NotFound();
            await assegnazione.Aggiungi(incident, account, account, ct);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // "Lascio": toglie chi la chiede dagli assegnatari. Idempotente se non c'era.
        g.MapDelete("/{id:guid}/presa-in-carico", async (Guid id, ClaimsPrincipal u, AssoAsteDbContext db, AssegnazioneService assegnazione, CancellationToken ct) =>
        {
            if (AssegnazioneService.AccountStaff(u) is not { } account) return Results.StatusCode(StatusCodes.Status403Forbidden);
            var incident = await db.Incidenti.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (incident is null) return Results.NotFound();
            await assegnazione.Rimuovi(incident, account, account, ct);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Richiesta inserita dallo staff (cliente al telefono): stesso flusso dell'acquisto dal sito, email di conferma al cliente compresa;
        // niente notifica interna, la pratica è già di chi la inserisce.
        g.MapPost("/", async (Acquisto.AcquistoRequest r, Guid? contattoId, ClaimsPrincipal u, Acquisto.AcquistoService s, AssoAsteDbContext db, Email.EmailService email, CancellationToken ct) =>
        {
            if (AssegnazioneService.AccountStaff(u) is not { } account) return Results.StatusCode(StatusCodes.Status403Forbidden);
            Acquisto.AcquistoCreato creato;
            try { creato = await s.Crea(r, ct, staff: account, contattoId: contattoId); }
            catch (Acquisto.AcquistoNonValidoException e) { return Results.BadRequest(new { message = e.Message }); }
            await Acquisto.AcquistoEndpoints.InviaSicuro(db, email, "acquisto-conferma", creato.IncidentId, [], ct);
            return Results.Created($"/incidenti/{creato.IncidentId}", creato);
        }).RequireAuthorization(Permessi.RichiesteGestisci);

        // Prodotti tra cui scegliere nel form: solo attivi, senza il Bollo (lo aggiunge il Backend).
        g.MapGet("/prodotti", async (AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Prodotti.AsNoTracking().Where(p => p.Attivo && !p.BolloDigitale).OrderBy(p => p.Nome)
                .Select(p => new { p.Id, p.Nome, p.Prezzo }).ToListAsync(ct)))
            .RequireAuthorization(Permessi.RichiesteGestisci);

        // Cliente già presente con questa email (lo stesso a cui si collegherà la richiesta): serve a precompilare il form. 204 = nessuno.
        g.MapGet("/contatto", async (string email, Acquisto.AcquistoService s, CancellationToken ct) =>
            await s.ContattoPerEmail(email, ct) is { } c
                ? Results.Ok(new { c.Id, c.Nome, c.Cognome, c.Cellulare, c.RagioneSociale, c.CodiceFiscale, c.PartitaIva, c.CodiceSdi, c.Pec, c.Indirizzo, c.Comune, c.Cap, c.Provincia })
                : Results.NoContent())
            .RequireAuthorization(Permessi.RichiesteGestisci);

        // Gestione dei colleghi assegnati: solo con il permesso di gestire le richieste.
        g.MapPost("/{id:guid}/assegnatari", async (Guid id, AssegnatarioRequest r, ClaimsPrincipal u, AssoAsteDbContext db, AssegnazioneService assegnazione, CancellationToken ct) =>
        {
            if (AssegnazioneService.AccountStaff(u) is not { } autore) return Results.StatusCode(StatusCodes.Status403Forbidden);
            if (await assegnazione.AccountStaffValido(r.Account, ct) is not { } account)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["account"] = ["Utente dello staff non trovato."] });
            var incident = await db.Incidenti.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (incident is null) return Results.NotFound();
            await assegnazione.Aggiungi(incident, account, autore, ct);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(Permessi.RichiesteGestisci);

        // account in query string (?account=DOM\x): il "\" nel percorso dell'URL non è affidabile.
        g.MapDelete("/{id:guid}/assegnatari", async (Guid id, string account, ClaimsPrincipal u, AssoAsteDbContext db, AssegnazioneService assegnazione, CancellationToken ct) =>
        {
            if (AssegnazioneService.AccountStaff(u) is not { } autore) return Results.StatusCode(StatusCodes.Status403Forbidden);
            var incident = await db.Incidenti.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (incident is null) return Results.NotFound();
            await assegnazione.Rimuovi(incident, account, autore, ct);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization(Permessi.RichiesteGestisci);

        // Staff tra cui scegliere i colleghi da assegnare: utenti attivi che hanno già fatto accesso al back-office.
        g.MapGet("/staff", async (AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok((await db.UtentiApp.AsNoTracking().Where(u => u.Attivo).Select(u => new { u.Account, u.NomeVisualizzato }).ToListAsync(ct))
                .Select(u => new Assegnatario(u.Account, AssegnazioneService.NomeMostrato(u.Account, u.NomeVisualizzato)))
                .OrderBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase)));
    }

    public const long MaxAllegatoNota = 10 * 1024 * 1024;
    static readonly FileExtensionContentTypeProvider TipiFile = new();

    /// <summary>Nota interna in timeline, con un allegato facoltativo (testo o file, almeno uno).</summary>
    public static async Task<IResult> AggiungiNota(Guid id, [FromForm] string? testo, IFormFile? file, ClaimsPrincipal u,
        AssoAsteDbContext db, Storage.IAllegatoStorage storage, AssegnazioneService assegnazione, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(testo) && file is null)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["testo"] = ["Scrivi una nota o allega un file."] });
        if (file is { Length: <= 0 or > MaxAllegatoNota })
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["file"] = ["Il file deve essere non vuoto e al massimo di 10 MB."] });
        var incident = await db.Incidenti.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (incident is null) return Results.NotFound();
        var nota = new Attivita { IncidentId = id, Tipo = TipoAttivita.Nota, Autore = u.Identity?.Name, Corpo = testo?.Trim() };
        if (file is not null)
        {
            await using var s = file.OpenReadStream();
            var percorso = await storage.Salva(Richieste.RichiesteContract.TicketNumber(incident), file.FileName, s, ct);
            var nome = Path.GetFileName(percorso);
            // Mime dall'estensione, non dal Content-Type del browser.
            nota.Allegati.Add(new AttivitaAllegato
            {
                AttivitaId = nota.Id, NomeFile = nome, Percorso = percorso, Dimensione = file.Length,
                Mime = TipiFile.TryGetContentType(nome, out var mime) ? mime : null,
            });
        }
        db.Attivita.Add(nota);
        if (AssegnazioneService.AccountStaff(u) is { } account) await assegnazione.AssegnaSeLibera(incident, account, ct);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/incidenti/{id}/timeline", new { nota.Id });
    }

    static async Task<IResult> Esegui(Func<Task<IResult>> azione)
    {
        try { return await azione(); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (TransizioneNonValidaException e) { return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict); }
    }
}
