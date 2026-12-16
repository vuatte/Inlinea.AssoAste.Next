using System.Text.Json;
using System.Text.Json.Nodes;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contatti;
using Inlinea.AssoAste.Backend.Features.PreistruttoriaOfferenti;
using Inlinea.AssoAste.Backend.Features.Richieste;

namespace Inlinea.AssoAste.Import;

/// <summary>Documento allegato a una nota del CRM (documentbody decodificato).</summary>
public record NotaFile(string NomeFile, string? Mime, byte[] Contenuto);

/// <summary>
/// JSON del CRM -> entità NUOVE (Id = LegacyCrmId = ID CRM). Si riusano i DTO e gli Applica del Backend (nomi di campo
/// verificati sulla sandbox) applicandoli a un'entità vuota: un campo assente o null nel CRM resta null. L'Importatore
/// copia poi tutti i valori sull'entità esistente (sovrascrittura totale).
/// </summary>
public static class Mappatura
{
    const string Fmt = "@OData.Community.Display.V1.FormattedValue";
    static readonly Guid FamigliaAcquirenti = Guid.Parse("f7f875a0-f841-f011-877a-7c1e5277c7eb");
    static readonly Guid FamigliaVenditori = Guid.Parse("0ace22ea-ef41-f011-877a-7c1e5277c7eb");
    static readonly Guid BolloDigitale = Guid.Parse("018507a9-476a-f111-a826-000d3ab84aaa");
    // Stessi GUID della migration BolloFatturazione: l'import sovrascrive tutto, quindi i flag vanno rimessi qui.
    static readonly Guid[] RichiedonoBollo = [Guid.Parse("1b7d7c8d-1342-f011-877a-7c1e5220dbd0"), Guid.Parse("f194757a-891c-f111-8341-000d3ab84eef")];
    const int TipoAcquirente = 806350000, TipoVenditore = 806350001, LavorazioneSi = 806350001;

    /// <summary>Null per le famiglie (productstructure 2) e per i prodotti di esempio Microsoft.</summary>
    public static Prodotto? ProdottoDa(JsonElement e)
    {
        var nome = Str(e, "name") ?? "";
        // shortcut: i prodotti di esempio si riconoscono dal nome "(sample)"; se lo staff ne rinomina uno, va escluso a mano.
        if (Int(e, "productstructure") == 2 || nome.Contains("(sample)", StringComparison.OrdinalIgnoreCase)) return null;
        var id = Id(e, "productid");
        var famiglia = Gid(e, "_parentproductid_value");
        return new Prodotto
        {
            Id = id, LegacyCrmId = id, Nome = nome,
            TipoPacchetto = famiglia == FamigliaAcquirenti ? TipoAcquirente : famiglia == FamigliaVenditori ? TipoVenditore : null,
            Prezzo = Dec(e, "price") ?? 0m,
            // Il prodotto CRM non ha IVA: vale la regola CRM "22 % predefinito"; il bollo è esente.
            AliquotaIva = id == BolloDigitale ? 0m : 22m,
            Attivo = Int(e, "statecode") is null or 0,
            BolloDigitale = id == BolloDigitale,
            RichiedeBollo = RichiedonoBollo.Contains(id),
        };
    }

    /// <summary>Componente di bundle (productassociation). Null per le associazioni disattivate.</summary>
    public static ProdottoComponente? ComponenteDa(JsonElement e)
    {
        if (Int(e, "statecode") is > 0) return null;
        var id = Id(e, "productassociationid");
        return new ProdottoComponente
        {
            Id = id, LegacyCrmId = id,
            BundleId = Gid(e, "_productid_value") ?? throw new InvalidOperationException("bundle mancante"),
            ComponenteId = Gid(e, "_associatedproduct_value") ?? throw new InvalidOperationException("componente mancante"),
            // Nel CRM la quantità è decimale; nel catalogo è un numero di pezzi (almeno 1).
            Quantita = Math.Max(1, (int)Math.Round(Dec(e, "quantity") ?? 1m)),
        };
    }

    public static Contatto ContattoDa(JsonElement e)
    {
        var id = Id(e, "contactid");
        var c = new Contatto { Id = id, LegacyCrmId = id };
        ContactEndpoints.Applica(c, e.Deserialize<ContactDto>()!);
        return c;
    }

    /// <summary>Azienda (account) del CRM come Contatto: alcune richieste create a mano nel CRM hanno un'azienda come cliente.</summary>
    public static Contatto AziendaDa(JsonElement e)
    {
        var id = Id(e, "accountid");
        var c = new Contatto { Id = id, LegacyCrmId = id };
        ContactEndpoints.Applica(c, e.Deserialize<ContactDto>()!); // stessi nomi di campo del contatto
        c.RagioneSociale = Str(e, "name");
        return c;
    }

    public static Incident IncidentDa(JsonElement e, bool? preistruttoriaCompletata)
    {
        var id = Id(e, "incidentid");
        // IncidentDto ha statecode/statuscode come stringhe (contratto verso il sito), il CRM li restituisce numerici.
        var json = JsonNode.Parse(e.GetRawText())!.AsObject();
        json.Remove("statecode");
        json.Remove("statuscode");
        var d = json.Deserialize<IncidentDto>()!;
        var i = new Incident { Id = id, LegacyCrmId = id };
        RichiesteContract.Applica(i, d);
        PagamentoCrm.DaCrm(i, d.Pagamento, d.Contratto);
        i.ContattoId = d.CustomerIdValue ?? System.Guid.Empty;
        i.TicketNumberCrm = d.TicketNumber;
        i.CreatoIl = d.CreatedOn ?? DateTime.UtcNow;
        i.TribunaleId = d.CourtIdValue;
        i.TipoProceduraId = d.ProcedureTypeIdValue;
        i.NotificaConsulente = Enum<StatoNotifica>(e, "var_statonotificaconsulente");
        i.FirmaNamirial = Enum<TipoFirmaNamirial>(e, "var_firmanamirial");
        i.StatoFirmaNamirial = Enum<StatoNotifica>(e, "var_statofirmanamirial");
        i.StatoId = StatoDaCrm.Calcola(Int(e, "statecode") ?? 0, Int(e, "var_lavorazioneiniziata") == LavorazioneSi,
            i.Contratto, i.StatoPagamento, preistruttoriaCompletata);
        return i;
    }

    public static IncidentRiga RigaDa(JsonElement e)
    {
        var id = Id(e, "var_case_productid");
        return new IncidentRiga
        {
            Id = id, LegacyCrmId = id,
            IncidentId = Gid(e, "_var_caseid_value") ?? System.Guid.Empty,
            ProdottoId = Gid(e, "_var_productid_value"),
            Nome = Str(e, "_var_productid_value" + Fmt) ?? "",
            Prezzo = Dec(e, "var_prezzo") ?? 0m,
            AliquotaIva = Dec(e, "var_ivapercentuale") ?? 0m,
            Sconto = Dec(e, "var_sconto") ?? 0m,
            Quantita = Int(e, "var_quantita") ?? 1,
        };
    }

    public static Preistruttoria PreistruttoriaDa(JsonElement e)
    {
        var d = e.Deserialize<PreistruttoriaDto>()!;
        var id = Id(e, "var_preistruttoriaid");
        var p = new Preistruttoria { Id = id, LegacyCrmId = id, IncidentId = d.CasoIdValue ?? System.Guid.Empty };
        PreistruttoriaContract.Applica(p, d);
        return p;
    }

    public static Offerente OfferenteDa(JsonElement e)
    {
        var d = e.Deserialize<OfferenteDto>()!;
        var id = Id(e, "var_offerenteid");
        var o = new Offerente { Id = id, LegacyCrmId = id, IncidentId = d.CasoIdValue ?? System.Guid.Empty };
        PreistruttoriaContract.Applica(o, d);
        return o;
    }

    public static (Attivita Nota, NotaFile? File) NotaDa(JsonElement e)
    {
        var id = Id(e, "annotationid");
        var a = new Attivita
        {
            Id = id, LegacyCrmId = id,
            IncidentId = Gid(e, "_objectid_value") ?? System.Guid.Empty,
            Tipo = TipoAttivita.Nota, Origine = OrigineAttivita.ImportCrm,
            Data = e.TryGetProperty("createdon", out var c) && c.ValueKind == JsonValueKind.String ? c.GetDateTime() : DateTime.UtcNow,
            Autore = Str(e, "_createdby_value" + Fmt),
            Oggetto = Str(e, "subject"),
            Corpo = Str(e, "notetext"),
        };
        var body = Str(e, "documentbody");
        NotaFile? f = e.TryGetProperty("isdocument", out var isDoc) && isDoc.ValueKind == JsonValueKind.True && !string.IsNullOrEmpty(body)
            ? new NotaFile(Str(e, "filename") ?? "allegato", Str(e, "mimetype"), Convert.FromBase64String(body))
            : null;
        return (a, f);
    }

    static System.Guid Id(JsonElement e, string p) =>
        Gid(e, p) ?? throw new InvalidOperationException($"Campo {p} mancante nel record CRM.");

    static string? Str(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static System.Guid? Gid(JsonElement e, string p) => System.Guid.TryParse(Str(e, p), out var g) ? g : null;

    static int? Int(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

    static decimal? Dec(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;

    static T? Enum<T>(JsonElement e, string p) where T : struct, System.Enum =>
        Int(e, p) is { } x && System.Enum.IsDefined(typeof(T), x) ? (T)(object)x : null;
}
