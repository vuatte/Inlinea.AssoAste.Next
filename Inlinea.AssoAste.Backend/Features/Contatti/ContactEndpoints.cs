using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Inlinea.AssoAste.Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Contatti;

/// <summary>Contratto JSON identico a Inlinea.AssoAste.BL.CRM.Contact: il sito cambia solo l'URL di base.</summary>
public class ContactDto
{
    [JsonPropertyName("contactid")] public Guid? Id { get; set; }
    [JsonPropertyName("firstname")] public string? FirstName { get; set; }
    [JsonPropertyName("lastname")] public string? LastName { get; set; }
    [JsonPropertyName("statecode")] public int? StateCode { get; set; }
    [JsonPropertyName("mobilephone")] public string? MobilePhone { get; set; }
    [JsonPropertyName("var_vatcode")] public string? Var_VatCode { get; set; }
    [JsonPropertyName("var_fiscalcode")] public string? Var_FiscalCode { get; set; }
    [JsonPropertyName("emailaddress1")] public string? EmailAddress1 { get; set; }
    [JsonPropertyName("address1_line1")] public string? Address { get; set; }
    [JsonPropertyName("address1_city")] public string? Comune { get; set; }
    [JsonPropertyName("address1_postalcode")] public string? Cap { get; set; }
    [JsonPropertyName("address1_stateorprovince")] public string? Provincia { get; set; }
    [JsonPropertyName("telephone1")] public string? Telephone1 { get; set; }
    [JsonPropertyName("emailaddress3")] public string? Pec { get; set; }
    [JsonPropertyName("var_codicesdi")] public string? Var_CodiceSdi { get; set; }
    [JsonPropertyName("customertypecode")] public int? CustomerTypeCode { get; set; }
    [JsonPropertyName("companyname")] public string? CompanyName { get; set; }
    [JsonPropertyName("var_globalidentifier")] public Guid? Var_GlobalIdentifier { get; set; }
}

public static partial class ContactEndpoints
{
    // shortcut: del filtro OData del CRM e' supportato solo "emailaddress1 eq '...'" (l'unico usato dal sito), upgrade se il sito ne usa altri.
    [GeneratedRegex(@"^\s*emailaddress1\s+eq\s+'((?:[^']|'')*)'\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex FiltroEmail();

    public static void MapContatti(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/contact").RequireAuthorization()
            .WithMetadata(new Security.ServiceResource("contact")).AddEndpointFilter<Security.ServiceTokenFilter>();

        g.MapGet("/", async (string? filter, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (filter is null) return Results.Ok(await db.Contatti.Select(c => ToDto(c)).ToListAsync(ct));
            var m = FiltroEmail().Match(filter);
            if (!m.Success) return Results.BadRequest(new { message = "Filtro non supportato." });
            var email = m.Groups[1].Value.Replace("''", "'");
            return Results.Ok(await db.Contatti.Where(c => c.Email == email).Select(c => ToDto(c)).ToListAsync(ct));
        });

        g.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await db.Contatti.FindAsync([id], ct) is { } c ? Results.Ok(ToDto(c)) : Results.NotFound());

        g.MapPost("/", async (ContactDto dto, AssoAsteDbContext db, CancellationToken ct) =>
        {
            var c = new Contatto();
            Applica(c, dto);
            db.Contatti.Add(c);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/contact/{c.Id}", ToDto(c));
        });

        // PUT e PATCH sono equivalenti: il sito invia oggetti parziali (campi null omessi).
        Delegate update = async (Guid id, ContactDto dto, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (await db.Contatti.FindAsync([id], ct) is not { } c) return Results.NotFound();
            Applica(c, dto);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/contact/{c.Id}", ToDto(c));
        };
        g.MapPut("/{id:guid}", update);
        g.MapPatch("/{id:guid}", update);
    }

    public static ContactDto ToDto(Contatto c) => new()
    {
        Id = c.Id, FirstName = c.Nome, LastName = c.Cognome, StateCode = c.Attivo ? 0 : 1, MobilePhone = c.Cellulare,
        Var_VatCode = c.PartitaIva, Var_FiscalCode = c.CodiceFiscale, EmailAddress1 = c.Email, Address = c.Indirizzo,
        Comune = c.Comune, Cap = c.Cap, Provincia = c.Provincia, Telephone1 = c.Telefono, Pec = c.Pec,
        Var_CodiceSdi = c.CodiceSdi, CustomerTypeCode = c.TipoCliente, CompanyName = c.RagioneSociale,
        Var_GlobalIdentifier = c.AnagraficaGlobalId,
    };

    /// <summary>Applica solo i campi valorizzati (semantica PATCH).</summary>
    public static void Applica(Contatto c, ContactDto d)
    {
        c.Nome = d.FirstName ?? c.Nome;
        c.Cognome = d.LastName ?? c.Cognome;
        c.Attivo = d.StateCode is { } s ? s == 0 : c.Attivo;
        c.Cellulare = d.MobilePhone ?? c.Cellulare;
        c.PartitaIva = d.Var_VatCode ?? c.PartitaIva;
        c.CodiceFiscale = d.Var_FiscalCode ?? c.CodiceFiscale;
        c.Email = d.EmailAddress1 ?? c.Email;
        c.Indirizzo = d.Address ?? c.Indirizzo;
        c.Comune = d.Comune ?? c.Comune;
        c.Cap = d.Cap ?? c.Cap;
        c.Provincia = d.Provincia ?? c.Provincia;
        c.Telefono = d.Telephone1 ?? c.Telefono;
        c.Pec = d.Pec ?? c.Pec;
        c.CodiceSdi = d.Var_CodiceSdi ?? c.CodiceSdi;
        c.TipoCliente = d.CustomerTypeCode ?? c.TipoCliente;
        c.RagioneSociale = d.CompanyName ?? c.RagioneSociale;
        c.AnagraficaGlobalId = d.Var_GlobalIdentifier ?? c.AnagraficaGlobalId;
    }
}
