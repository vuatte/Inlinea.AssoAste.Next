using System.Security.Claims;
using System.Text.Json.Serialization;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Security;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Richieste;

/// <summary>Contratto JSON identico a Inlinea.AssoAste.BL.CRM.Annotation: una "annotation" del CRM e' una riga di timeline.</summary>
public class AnnotationDto
{
    [JsonPropertyName("annotationid")] public Guid? Id { get; set; }
    [JsonPropertyName("subject")] public string? Subject { get; set; }
    [JsonPropertyName("notetext")] public string? NoteText { get; set; }
    [JsonPropertyName("filename")] public string? FileName { get; set; }
    [JsonPropertyName("mimetype")] public string? MimeType { get; set; }
    [JsonPropertyName("isdocument")] public bool? IsDocument { get; set; }
    [JsonPropertyName("createdon")] public DateTime? CreatedOn { get; set; }
    [JsonPropertyName("modifiedon")] public DateTime? ModifiedOn { get; set; }
    [JsonPropertyName("documentbody")] public string? DocumentBody { get; set; }
}

public static class AnnotazioniEndpoints
{
    // shortcut: l'allegato viaggia in base64 nel JSON (come col CRM), quindi sta tutto in memoria; tetto a 25 MB, upgrade a multipart se servono file piu' grandi.
    const int MaxBase64 = 35 * 1024 * 1024;

    public static void MapAnnotazioni(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/incident").RequireAuthorization()
            .WithMetadata(new ServiceResource("incident")).AddEndpointFilter<ServiceTokenFilter>();

        // Solo i documenti, dal piu' recente.
        g.MapGet("/getannotations", async (Guid incidentId, AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok((await Query(db, incidentId).Where(a => a.Allegati.Any()).OrderByDescending(a => a.Data).ToListAsync(ct)).Select(a => ToDto(a))));

        g.MapGet("/gettimeline", async (Guid incidentId, AssoAsteDbContext db, CancellationToken ct) =>
            Results.Ok((await Query(db, incidentId).OrderByDescending(a => a.Data).ToListAsync(ct)).Select(a => ToDto(a))));

        g.MapPost("/createannotation", async (Guid incidentId, AnnotationDto d, ClaimsPrincipal u, AssoAsteDbContext db, IAllegatoStorage storage, CancellationToken ct) =>
        {
            var incident = await db.Incidenti.FindAsync([incidentId], ct);
            if (incident is null) return Results.NotFound();
            var a = new Attivita
            {
                IncidentId = incidentId, Tipo = TipoAttivita.Nota, Oggetto = d.Subject, Corpo = d.NoteText,
                Autore = u.FindFirstValue("sub") ?? u.Identity?.Name,
            };
            if (d.IsDocument == true)
            {
                if (string.IsNullOrWhiteSpace(d.FileName) || string.IsNullOrEmpty(d.DocumentBody))
                    return Results.BadRequest(new { message = "Per un documento servono filename e documentbody." });
                if (d.DocumentBody.Length > MaxBase64)
                    return Results.Problem("Allegato troppo grande.", statusCode: StatusCodes.Status413PayloadTooLarge);
                byte[] bytes;
                try { bytes = Convert.FromBase64String(d.DocumentBody); }
                catch (FormatException) { return Results.BadRequest(new { message = "documentbody non e' base64 valido." }); }
                using var ms = new MemoryStream(bytes);
                var percorso = await storage.Salva(RichiesteContract.TicketNumber(incident), d.FileName, ms, ct);
                a.Allegati.Add(new AttivitaAllegato { AttivitaId = a.Id, NomeFile = Path.GetFileName(percorso), Mime = d.MimeType, Percorso = percorso, Dimensione = bytes.Length });
            }
            db.Attivita.Add(a);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToDto(a));
        });

        g.MapGet("/downloadannotation", async (Guid annotationId, AssoAsteDbContext db, IAllegatoStorage storage, CancellationToken ct) =>
        {
            var a = await db.Attivita.Include(x => x.Allegati).FirstOrDefaultAsync(x => x.Id == annotationId, ct);
            var all = a?.Allegati.FirstOrDefault();
            if (all is null) return Results.NotFound();
            await using var s = storage.Apri(all.Percorso);
            using var ms = new MemoryStream();
            await s.CopyToAsync(ms, ct);
            var dto = ToDto(a!, all);
            dto.DocumentBody = Convert.ToBase64String(ms.ToArray());
            return Results.Ok(dto);
        });
    }

    static IQueryable<Attivita> Query(AssoAsteDbContext db, Guid incidentId) =>
        db.Attivita.Include(a => a.Allegati).Where(a => a.IncidentId == incidentId);

    public static AnnotationDto ToDto(Attivita a, AttivitaAllegato? all = null)
    {
        all ??= a.Allegati.FirstOrDefault();
        return new()
        {
            Id = a.Id, Subject = a.Oggetto, NoteText = a.Corpo, FileName = all?.NomeFile, MimeType = all?.Mime,
            IsDocument = all is not null, CreatedOn = a.Data, ModifiedOn = a.Data,
        };
    }
}
