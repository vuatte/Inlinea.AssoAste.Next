using Inlinea.AssoAste.Backend.Security;

namespace Inlinea.AssoAste.Backend.Features.AccountSito;

public record MessaggioErrore(string Message);
public record LoginRichiesta(string Email, string Password);
public record EmailRichiesta(string Email);
public record ConsumaRichiesta(string Token, string Scopo, string? NuovaPassword);
public record CambioPasswordRichiesta(string Attuale, string Nuova);

/// <summary>Utenti del sito: solo token di servizio (risorsa "account"). Le email di accesso partono in background: 202 senza attendere.</summary>
public static class AccountSitoEndpoints
{
    public const string Risorsa = "account";
    const string DatiNonValidi = "Dati non validi.";
    const string LinkNonValido = "Il link non è valido o è scaduto.";

    static IResult Errore(int stato, string messaggio) => Results.Json(new MessaggioErrore(messaggio), statusCode: stato);

    /// <summary>AccountNonValidoException -> 400 con il solo messaggio destinato al cliente.</summary>
    public static async ValueTask<object?> MappaErroriAccount(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        try { return await next(ctx); }
        catch (AccountNonValidoException e) { return Errore(400, e.Message); }
    }

    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sito/account")
            .RequireAuthorization(ServiceTokenFilter.PolicySoloServizio).WithMetadata(new ServiceResource(Risorsa))
            .AddEndpointFilter<ServiceTokenFilter>()
            .AddEndpointFilter(MappaErroriAccount);

        g.MapPost("/login", Login);
        g.MapPost("/magic-link", MagicLink);
        g.MapPost("/registrazione", Registrazione);
        g.MapPost("/recupero-password", RecuperoPassword);
        g.MapPost("/token/consuma", Consuma);
        g.MapGet("/consensi", async (AccountSitoService s, CancellationToken ct) => Results.Ok(await s.Consensi(ct)));
        g.MapGet("/utenti/{id:int}", Profilo);
        g.MapPut("/utenti/{id:int}", Aggiorna);
        g.MapPost("/utenti/{id:int}/password", CambiaPassword);
        g.MapGet("/utenti/{id:int}/pratiche", async (int id, PraticheSitoService s, CancellationToken ct) => Results.Ok(await s.Elenco(id, ct)));
        g.MapGet("/utenti/{id:int}/pratiche/{praticaId:guid}/contratto", ContrattoPratica);
        g.MapPost("/utenti/{id:int}/pratiche/{praticaId:guid}/contabile", ContabilePratica).DisableAntiforgery();
        g.MapPost("/utenti/{id:int}/pratiche/{praticaId:guid}/firma", FirmaPratica);
    }

    // Pratica di un altro utente o inesistente: 404, senza dire quale dei due.
    public static async Task<IResult> ContrattoPratica(int id, Guid praticaId, PraticheSitoService s, CancellationToken ct) =>
        await s.Contratto(id, praticaId, ct) is { } f ? Results.File(f.Contenuto, f.Mime, f.NomeFile) : Results.NotFound();

    public static async Task<IResult> ContabilePratica(int id, Guid praticaId, IFormFile? file, PraticheSitoService s, CancellationToken ct)
    {
        if (file is null) return Errore(400, "Nessun file selezionato.");
        try
        {
            await using var contenuto = file.OpenReadStream();
            return await s.CaricaContabile(id, praticaId, file.FileName, contenuto, file.Length, ct) ? Results.NoContent() : Results.NotFound();
        }
        catch (Contratto.ContrattoNonValidoException e) { return Errore(400, e.Message); }
    }

    public static async Task<IResult> FirmaPratica(int id, Guid praticaId, PraticheSitoService s, CancellationToken ct)
    {
        try { return await s.UrlFirma(id, praticaId, ct) is { } url ? Results.Ok(new { url }) : Results.NotFound(); }
        catch (Contratto.ContrattoNonValidoException e) { return Errore(400, e.Message); }
    }

    public static async Task<IResult> Login(LoginRichiesta r, AccountSitoService s, CancellationToken ct) =>
        r is not { Email: not null, Password: not null } ? Errore(400, DatiNonValidi) :
        await s.Login(r.Email, r.Password, ct) is { } u ? Results.Ok(u) : Errore(401, "Email o password non corretti.");

    public static async Task<IResult> MagicLink(EmailRichiesta r, AccountSitoService s, CancellationToken ct)
    { await s.RichiediMagicLink(r.Email, ct); return Results.Accepted(); }

    public static async Task<IResult> Registrazione(DatiRegistrazione d, AccountSitoService s, CancellationToken ct)
    {
        if (d is not { Password: not null, Consensi: not null }) return Errore(400, DatiNonValidi);
        await s.Registra(d, ct);
        return Results.Accepted();
    }

    public static async Task<IResult> RecuperoPassword(EmailRichiesta r, AccountSitoService s, CancellationToken ct)
    { await s.RichiediReset(r.Email, ct); return Results.Accepted(); }

    public static async Task<IResult> Consuma(ConsumaRichiesta r, AccountSitoService s, CancellationToken ct)
    {
        // Solo i nomi esatti dell'enum (niente numeri ne' liste con virgola).
        if (r.Token is null || r.Scopo is null || !Enum.GetNames<ScopoToken>().Contains(r.Scopo, StringComparer.OrdinalIgnoreCase)) return Errore(400, LinkNonValido);
        var scopo = Enum.Parse<ScopoToken>(r.Scopo, true);
        return await s.ConsumaToken(r.Token, scopo, r.NuovaPassword, ct) is { } u ? Results.Ok(u) : Errore(400, LinkNonValido);
    }

    public static async Task<IResult> Profilo(int id, AccountSitoService s, CancellationToken ct) =>
        await s.Profilo(id, ct) is { } p ? Results.Ok(p) : Results.NotFound();

    public static async Task<IResult> Aggiorna(int id, DatiProfilo d, AccountSitoService s, CancellationToken ct)
    {
        if (d?.Consensi is null) return Errore(400, DatiNonValidi);
        await s.AggiornaProfilo(id, d, ct);
        return Results.NoContent();
    }

    public static async Task<IResult> CambiaPassword(int id, CambioPasswordRichiesta r, AccountSitoService s, CancellationToken ct) =>
        r is not { Attuale: not null, Nuova: not null } ? Errore(400, DatiNonValidi) :
        await s.CambiaPassword(id, r.Attuale, r.Nuova, ct) ? Results.NoContent() : Errore(400, "La password attuale non è corretta.");
}
