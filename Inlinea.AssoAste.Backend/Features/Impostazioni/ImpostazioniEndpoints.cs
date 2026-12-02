using System.Security.Claims;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Accessi;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.Impostazioni;

public record ImpostazioniDto(string CanaleEmailFirma, DateTime? ModificatoIl, string? ModificatoDa);
public record ImpostazioniRequest(string? CanaleEmailFirma);

public static class ImpostazioniEndpoints
{
    public static async Task<IResult> Salva(ImpostazioniRequest r, ImpostazioniService svc, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!Enum.TryParse<CanaleEmailFirma>(r.CanaleEmailFirma, ignoreCase: true, out var canale) || !Enum.IsDefined(canale))
            return Results.BadRequest((object)new { message = "Canale email di firma non valido (DocuSign o AssoAste)." });
        await svc.ImpostaCanaleEmailFirma(canale, user.NomeAttore(), ct);
        Log.Information("Impostazioni: {Chi} imposta Firma.CanaleEmail = {Valore}", user.NomeAttore(), canale);
        return Results.NoContent();
    }

    public static void Map(WebApplication app)
    {
        var g = app.MapGroup("/api/impostazioni").RequireAuthorization(Permessi.ImpostazioniGestisci);

        g.MapGet("/", async (ImpostazioniService svc, CancellationToken ct) =>
        {
            var riga = await svc.Riga(ct);
            // UTC esplicito: datetime2 torna senza Kind e il JSON deve avere la "Z".
            DateTime? quando = riga?.ModificatoIl is { } d ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : null;
            return Results.Ok(new ImpostazioniDto((await svc.CanaleEmailFirma(ct)).ToString(), quando, riga?.ModificatoDa));
        });

        g.MapPut("/", Salva);
    }
}
