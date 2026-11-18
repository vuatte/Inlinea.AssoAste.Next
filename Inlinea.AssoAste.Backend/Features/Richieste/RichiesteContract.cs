using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Incidenti;
using Inlinea.AssoAste.Backend.Security;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Backend.Features.Richieste;

/// <summary>Contratto JSON identico a Inlinea.AssoAste.BL.CRM.Incident (nomi dei campi del CRM).</summary>
public class IncidentDto
{
    [JsonPropertyName("incidentid")] public Guid? Id { get; set; }
    [JsonPropertyName("var_tipologiaofferente")] public int? TipologiaOfferente { get; set; }
    [JsonPropertyName("var_tipopacchetto")] public int? TipoPacchetto { get; set; }
    [JsonPropertyName("ticketnumber")] public string? TicketNumber { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("statecode")] public string? StateCode { get; set; }
    [JsonPropertyName("statuscode")] public string? StatusCode { get; set; }
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("caseorigincode")] public int? CaseOriginCode { get; set; }
    [JsonPropertyName("casetypecode")] public int? CaseTypeCode { get; set; }
    [JsonPropertyName("_customerid_value")] public Guid? CustomerIdValue { get; set; }
    [JsonPropertyName("var_pagamento")] public int? Pagamento { get; set; }
    [JsonPropertyName("var_contratto")] public int? Contratto { get; set; }
    [JsonPropertyName("var_preistruttoriaid@odata.bind")] public string? PreistruttoriaBind { get; set; }
    [JsonPropertyName("customerid_contact@odata.bind")] public string? CustomerBind { get; set; }
    [JsonPropertyName("_var_preistruttoriaid_value")] public string? PreistruttoriaIdValue { get; set; }
    [JsonPropertyName("createdon")] public DateTime? CreatedOn { get; set; }
    [JsonPropertyName("var_role")] public string? Ruolo { get; set; }
    [JsonPropertyName("var_procedure_number")] public string? NumeroProcedura { get; set; }
    [JsonPropertyName("var_year_procedure")] public string? AnnoProcedura { get; set; }
    [JsonPropertyName("_var_courtid_value")] public Guid? CourtIdValue { get; set; }
    [JsonPropertyName("var_courtid@odata.bind")] public string? CourtBind { get; set; }
    [JsonPropertyName("_var_procedure_typeid_value")] public Guid? ProcedureTypeIdValue { get; set; }
    [JsonPropertyName("var_procedure_typeid@odata.bind")] public string? ProcedureTypeBind { get; set; }
    [JsonPropertyName("var_lotto")] public string? Lotto { get; set; }
    [JsonPropertyName("var_auction_id")] public string? AuctionId { get; set; }
    [JsonPropertyName("var_terminepresentazioneofferte")] public DateTime? TerminePresentazioneOfferte { get; set; }
    [JsonPropertyName("var_statonotificapostfirma")] public int? NotificaPostFirma { get; set; }
    [JsonPropertyName("var_docusign_envelopeid")] public string? DocuSignEnvelopeId { get; set; }
    [JsonPropertyName("var_lavorazioneiniziata")] public int? LavorazioneIniziata { get; set; }
}

/// <summary>Contratto JSON identico a Inlinea.AssoAste.BL.CRM.CaseProduct.</summary>
public class CaseProductDto
{
    [JsonPropertyName("var_case_productid")] public Guid? Id { get; set; }
    [JsonPropertyName("var_name")] public string? Name { get; set; }
    [JsonPropertyName("var_caseid@odata.bind")] public string? CaseBind { get; set; }
    [JsonPropertyName("var_productid@odata.bind")] public string? ProductBind { get; set; }
    [JsonPropertyName("_var_caseid_value")] public Guid? CaseIdValue { get; set; }
    [JsonPropertyName("_var_productid_value")] public Guid? ProductIdValue { get; set; }
    [JsonPropertyName("var_ivapercentuale")] public int? IvaPercentuale { get; set; }
}

public static partial class RichiesteContract
{
    const int LavorazioneNo = 806350000, LavorazioneSi = 806350001;

    [GeneratedRegex(@"\(([0-9a-fA-F\-]{36})\)")] private static partial Regex GuidInParentesi();
    // shortcut: del filtro OData e' supportato solo "_var_caseid_value eq <guid>" (l'unico usato dal sito per i case product).
    [GeneratedRegex(@"^\s*_var_caseid_value\s+eq\s+([0-9a-fA-F\-]{36})\s*$", RegexOptions.IgnoreCase)] private static partial Regex FiltroCaso();

    /// <summary>Estrae il GUID da un riferimento OData come "/contacts(guid)".</summary>
    public static Guid? Bind(string? s) => s is not null && GuidInParentesi().Match(s) is { Success: true } m ? Guid.Parse(m.Groups[1].Value) : null;

    public static string TicketNumber(Incident i) =>
        i.TicketNumberCrm ?? $"CAS-{i.Numero:D5}-{i.Id.ToString("N")[..6].ToUpperInvariant()}";

    public static (string State, string Status) CodiciCrm(int statoId) => statoId switch
    {
        6 => ("1", "5"),   // Completata -> Resolved / Problem Solved
        7 => ("2", "6"),   // Annullata  -> Cancelled
        _ => ("0", "1"),   // Active / In Progress
    };

    public static IncidentDto ToDto(Incident i, Guid? preistruttoriaId)
    {
        var (state, status) = CodiciCrm(i.StatoId);
        return new()
        {
            Id = i.Id, TicketNumber = TicketNumber(i), Title = i.Titolo, Description = i.Descrizione, StateCode = state, StatusCode = status,
            CaseOriginCode = 3, CaseTypeCode = 100001, CustomerIdValue = i.ContattoId, CreatedOn = i.CreatoIl,
            TipologiaOfferente = i.TipologiaOfferente, TipoPacchetto = i.TipoPacchetto,
            Pagamento = PagamentoCrm.VersoCrm(i), Contratto = PagamentoCrm.ContrattoVersoCrm(i.Contratto), PreistruttoriaIdValue = preistruttoriaId?.ToString(),
            Ruolo = i.Ruolo, NumeroProcedura = i.NumeroProcedura, AnnoProcedura = i.AnnoProcedura,
            CourtIdValue = i.TribunaleId, ProcedureTypeIdValue = i.TipoProceduraId, Lotto = i.Lotto, AuctionId = i.IdAsta,
            TerminePresentazioneOfferte = i.TerminePresentazioneOfferte, NotificaPostFirma = (int?)i.NotificaPostFirma,
            DocuSignEnvelopeId = i.DocuSignEnvelopeId,
            // Derivato dallo stato: lo staff cambia stato dall'endpoint /incidenti/{id}/stato.
            LavorazioneIniziata = i.StatoId is 5 or 6 ? LavorazioneSi : LavorazioneNo,
        };
    }

    /// <summary>Applica solo i campi valorizzati (semantica PATCH). Stato e lavorazione non si cambiano da qui.</summary>
    public static void Applica(Incident i, IncidentDto d)
    {
        i.Titolo = d.Title ?? i.Titolo;
        i.Descrizione = d.Description ?? i.Descrizione;
        i.TipologiaOfferente = d.TipologiaOfferente ?? i.TipologiaOfferente;
        i.TipoPacchetto = d.TipoPacchetto ?? i.TipoPacchetto;
        // Contratto e pagamento non si scrivono da qui: li cambiano solo le azioni del nuovo flusso (spec contratto-pagamenti, par. 10bis).
        if (d.NotificaPostFirma is { } n && Enum.IsDefined((StatoNotifica)n)) i.NotificaPostFirma = (StatoNotifica)n;
        i.Ruolo = d.Ruolo ?? i.Ruolo;
        i.NumeroProcedura = d.NumeroProcedura ?? i.NumeroProcedura;
        i.AnnoProcedura = d.AnnoProcedura ?? i.AnnoProcedura;
        i.TribunaleId = Bind(d.CourtBind) ?? i.TribunaleId;
        i.TipoProceduraId = Bind(d.ProcedureTypeBind) ?? i.TipoProceduraId;
        i.Lotto = d.Lotto ?? i.Lotto;
        i.IdAsta = d.AuctionId ?? i.IdAsta;
        i.TerminePresentazioneOfferte = d.TerminePresentazioneOfferte ?? i.TerminePresentazioneOfferte;
        i.DocuSignEnvelopeId = d.DocuSignEnvelopeId ?? i.DocuSignEnvelopeId;
    }

    /// <summary>Alla creazione dal sito var_pagamento è la scelta del cliente al checkout: vale solo come preferenza.</summary>
    public static MetodoPagamento? PreferenzaDaCrm(int? varPagamento) => varPagamento switch
    {
        PagamentoCrm.Stripe => MetodoPagamento.Carta,
        PagamentoCrm.Manuale => MetodoPagamento.Bonifico,
        _ => null,
    };

    static void AvvisaCampiIgnorati(IncidentDto d)
    {
        if (d.Pagamento is not null || d.Contratto is not null)
            Serilog.Log.Warning("API incident: var_pagamento={Pagamento} / var_contratto={Contratto} ignorati (solo lettura)", d.Pagamento, d.Contratto);
    }

    public static void MapRichieste(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/incident").RequireAuthorization()
            .WithMetadata(new ServiceResource("incident")).AddEndpointFilter<ServiceTokenFilter>();

        g.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await db.Incidenti.FindAsync([id], ct) is { } i ? Results.Ok(ToDto(i, await PreistruttoriaId(db, id, ct))) : Results.NotFound());

        g.MapGet("/searchbycustomer", async (Guid customerId, AssoAsteDbContext db, CancellationToken ct) =>
        {
            var lista = await db.Incidenti.Where(i => i.ContattoId == customerId).OrderByDescending(i => i.CreatoIl).ToListAsync(ct);
            var pre = await db.Preistruttorie.Where(p => lista.Select(i => i.Id).Contains(p.IncidentId)).ToDictionaryAsync(p => p.IncidentId, p => p.Id, ct);
            return Results.Ok(lista.Select(i => ToDto(i, pre.GetValueOrDefault(i.Id))));
        });

        g.MapPost("/", async (IncidentDto d, AssoAsteDbContext db, IncidentStateService stati, CancellationToken ct) =>
        {
            var contattoId = Bind(d.CustomerBind);
            if (contattoId is null || !await db.Contatti.AnyAsync(c => c.Id == contattoId, ct))
                return Results.BadRequest(new { message = "Contatto mancante o inesistente (customerid_contact@odata.bind)." });
            var i = new Incident { ContattoId = contattoId.Value, StatoId = 1, PreferenzaPagamento = PreferenzaDaCrm(d.Pagamento) };
            Applica(i, d);
            db.Incidenti.Add(i);
            await db.SaveChangesAsync(ct);
            await stati.Applica(i.Id, "PraticaCreata", "sistema", ct: ct);
            return Results.Created($"/api/incident/{i.Id}", ToDto(i, null));
        });

        Delegate update = async (Guid id, IncidentDto d, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (await db.Incidenti.FindAsync([id], ct) is not { } i) return Results.NotFound();
            AvvisaCampiIgnorati(d);
            Applica(i, d);
            i.AggiornatoIl = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/incident/{i.Id}", ToDto(i, await PreistruttoriaId(db, id, ct)));
        };
        g.MapPut("/{id:guid}", update);
        g.MapPatch("/{id:guid}", update);

        var cp = app.MapGroup("/api/caseproduct").RequireAuthorization()
            .WithMetadata(new ServiceResource("caseproduct")).AddEndpointFilter<ServiceTokenFilter>();

        cp.MapGet("/", async (string? filter, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (filter is null || FiltroCaso().Match(filter) is not { Success: true } m)
                return Results.BadRequest(new { message = "Filtro non supportato." });
            var caso = Guid.Parse(m.Groups[1].Value);
            var righe = await db.IncidentRighe.Where(r => r.IncidentId == caso).ToListAsync(ct);
            return Results.Ok(await ToDtoRighe(db, righe, ct));
        });

        cp.MapGet("/{id:guid}", async (Guid id, AssoAsteDbContext db, CancellationToken ct) =>
            await db.IncidentRighe.FindAsync([id], ct) is { } r ? Results.Ok((await ToDtoRighe(db, [r], ct))[0]) : Results.NotFound());

        cp.MapPost("/", async (CaseProductDto d, AssoAsteDbContext db, CancellationToken ct) =>
        {
            var incidentId = Bind(d.CaseBind);
            var prodottoRef = Bind(d.ProductBind);
            if (incidentId is null || !await db.Incidenti.AnyAsync(i => i.Id == incidentId, ct))
                return Results.BadRequest(new { message = "Richiesta mancante o inesistente (var_caseid@odata.bind)." });
            var prodotto = await db.Prodotti.FirstOrDefaultAsync(p => p.Id == prodottoRef || p.LegacyCrmId == prodottoRef, ct);
            if (prodotto is null)
                return Results.BadRequest(new { message = "Prodotto inesistente: il catalogo va popolato (var_productid@odata.bind)." });
            // Nome, prezzo e IVA sono una copia fatta al momento dell'acquisto.
            var r = new IncidentRiga
            {
                IncidentId = incidentId.Value, ProdottoId = prodotto.Id, Nome = d.Name ?? prodotto.Nome,
                Prezzo = prodotto.Prezzo, AliquotaIva = d.IvaPercentuale ?? prodotto.AliquotaIva,
            };
            db.IncidentRighe.Add(r);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/caseproduct/{r.Id}", (await ToDtoRighe(db, [r], ct))[0]);
        });

        cp.MapPut("/{id:guid}", async (Guid id, CaseProductDto d, AssoAsteDbContext db, CancellationToken ct) =>
        {
            if (await db.IncidentRighe.FindAsync([id], ct) is not { } r) return Results.NotFound();
            r.Nome = d.Name ?? r.Nome;
            if (d.IvaPercentuale is { } iva) r.AliquotaIva = iva;
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/caseproduct/{r.Id}", (await ToDtoRighe(db, [r], ct))[0]);
        });
    }

    static Task<Guid?> PreistruttoriaId(AssoAsteDbContext db, Guid incidentId, CancellationToken ct) =>
        db.Preistruttorie.Where(p => p.IncidentId == incidentId).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);

    // Il sito confronta l'id prodotto con i GUID CRM di ProductIds.cs: si restituisce LegacyCrmId se esiste.
    static async Task<List<CaseProductDto>> ToDtoRighe(AssoAsteDbContext db, List<IncidentRiga> righe, CancellationToken ct)
    {
        var ids = righe.Select(r => r.ProdottoId).Where(x => x != null).ToList();
        var legacy = await db.Prodotti.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.LegacyCrmId ?? p.Id, ct);
        return righe.Select(r => new CaseProductDto
        {
            Id = r.Id, Name = r.Nome, CaseIdValue = r.IncidentId, IvaPercentuale = (int)Math.Round(r.AliquotaIva),
            ProductIdValue = r.ProdottoId is { } p ? legacy.GetValueOrDefault(p, p) : null,
        }).ToList();
    }
}
