using System.Text.Json;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Richieste;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;

namespace Inlinea.AssoAste.Import;

/// <summary>
/// Importa tutto il CRM nel DB: upsert per Id (= ID CRM), sovrascrittura totale dei campi, nessuna cancellazione.
/// Ordine: prodotti, componenti dei bundle, contatti, richieste, righe, preistruttorie, offerenti, note. Con prova = true non scrive né DB né file.
/// </summary>
public class Importatore(AssoAsteDbContext db, IFonteCrm crm, IAllegatoStorage storage, Uri origine, bool prova)
{
    readonly Riepilogo _r = new();

    public async Task<Riepilogo> Esegui(CancellationToken ct)
    {
        // Protezione: un DB già importato da un'altra organizzazione CRM non si tocca (sandbox e produzione mai mescolate).
        var marcatore = $"Origine: {origine.Host};";
        if (await db.Attivita.AnyAsync(a => a.Tipo == TipoAttivita.Sistema && a.Origine == OrigineAttivita.ImportCrm
                                            && !a.Corpo!.StartsWith(marcatore), ct))
            throw new InvalidOperationException($"DB già importato da un'altra organizzazione CRM: import da {origine.Host} rifiutato.");

        await Importa("products", "$select=productid,name,_parentproductid_value,productstructure,price,statecode", db.Prodotti,
            Mappatura.ProdottoDa, (p, _) => Task.FromResult<string?>(null), ct);
        await Importa("productassociations", "$select=productassociationid,_productid_value,_associatedproduct_value,quantity,statecode", db.ProdottiComponenti,
            Mappatura.ComponenteDa, async (c, _) =>
                await db.Prodotti.FindAsync([c.BundleId], ct) is null ? $"bundle {c.BundleId} non presente"
                : await db.Prodotti.FindAsync([c.ComponenteId], ct) is null ? $"componente {c.ComponenteId} non presente"
                : await db.ProdottiComponenti.AnyAsync(x => x.BundleId == c.BundleId && x.ComponenteId == c.ComponenteId && x.Id != c.Id, ct)
                    ? "componente già presente nel bundle (inserito nel nuovo sistema)" : null, ct);
        // Contatti e aziende finiscono entrambi in crm.Contatto: "solo nel nuovo DB" si valuta sull'unione, dopo le aziende.
        var vistiContatti = new HashSet<Guid>();
        await Importa("contacts", "", db.Contatti, Mappatura.ContattoDa, (c, _) => Task.FromResult<string?>(null), ct, visti: vistiContatti, segnala: false);
        await Importa("accounts", "", db.Contatti, Mappatura.AziendaDa, (c, _) => Task.FromResult<string?>(null), ct, visti: vistiContatti);

        // Una sola preistruttoria per richiesta (indice unico): nel CRM alcune richieste ne hanno due. Si tiene quella
        // indicata dalla richiesta (_var_preistruttoriaid_value), altrimenti la prima letta; le altre si scartano e segnalano.
        // Serve prima delle richieste: "completata" entra nella regola dello stato.
        var richieste = await Leggi("incidents", "", ct);
        var indicata = new Dictionary<Guid, Guid>();
        foreach (var e in richieste)
            if (Gid(e, "incidentid") is { } inc && Gid(e, "_var_preistruttoriaid_value") is { } pre) indicata[inc] = pre;
        var preistruttorie = await Leggi("var_preistruttorias", "", ct);
        var scelta = new Dictionary<Guid, Guid>();
        var completata = new Dictionary<Guid, bool>();
        foreach (var e in preistruttorie)
        {
            if (Gid(e, "_var_casoid_value") is not { } g || Gid(e, "var_preistruttoriaid") is not { } id) continue;
            // L'indicazione conta solo se punta a una preistruttoria di questa stessa richiesta.
            var preferita = indicata.TryGetValue(g, out var ind)
                && preistruttorie.Any(p => Gid(p, "var_preistruttoriaid") == ind && Gid(p, "_var_casoid_value") == g) ? ind : (Guid?)null;
            if (preferita is { } pf ? pf != id : scelta.ContainsKey(g)) continue;
            scelta[g] = id;
            completata[g] = e.TryGetProperty("var_preistruttoriacompletata", out var v) && v.ValueKind == JsonValueKind.True;
        }

        var nuoveRichieste = new List<Incident>();
        await Importa("incidents", "", db.Incidenti,
            e => Mappatura.IncidentDa(e, completata.TryGetValue(Guid.Parse(e.GetProperty("incidentid").GetString()!), out var c) ? c : null),
            async (i, _) => await db.Contatti.FindAsync([i.ContattoId], ct) is null ? $"contatto {i.ContattoId} non presente" : null,
            ct, conserva: (vecchio, nuovo) => nuovo.Numero = vecchio.Numero, creato: nuoveRichieste.Add, dati: richieste);
        foreach (var i in nuoveRichieste)
            db.Attivita.Add(new Attivita
            {
                IncidentId = i.Id, Tipo = TipoAttivita.Sistema, Origine = OrigineAttivita.ImportCrm, Autore = "import",
                Oggetto = "Importata dal CRM",
                Corpo = $"{marcatore} stato: {(await db.Stati.FindAsync([i.StatoId], ct))?.Nome ?? i.StatoId.ToString()}",
            });
        await Salva(ct);

        await Importa("var_case_products", "", db.IncidentRighe, Mappatura.RigaDa, async (r, _) =>
            await Richiesta(r.IncidentId, ct) is null ? $"richiesta {r.IncidentId} non presente"
            : r.ProdottoId is { } p && await db.Prodotti.FindAsync([p], ct) is null ? $"prodotto {p} non presente" : null, ct);
        await Importa("var_preistruttorias", "", db.Preistruttorie, Mappatura.PreistruttoriaDa, async (p, e) =>
            await RichiestaPresente<Preistruttoria>(x => x.IncidentId, ct)(p, e) is { } motivo ? motivo
            : scelta.GetValueOrDefault(p.IncidentId) != p.Id ? $"altra preistruttoria per la richiesta {p.IncidentId} (tenuta {scelta.GetValueOrDefault(p.IncidentId)})"
            : await db.Preistruttorie.AnyAsync(x => x.IncidentId == p.IncidentId && x.Id != p.Id, ct) ? $"la richiesta {p.IncidentId} ha già un'altra preistruttoria nel DB"
            : null, ct, dati: preistruttorie);
        await Importa("var_offerentes", "", db.Offerenti, Mappatura.OfferenteDa, RichiestaPresente<Offerente>(o => o.IncidentId, ct), ct);
        await ImportaNote(ct);

        if (!prova && db.Database.IsSqlServer() && await Numerazione.Riallinea(db, ct) is { } avviso) _r.Avvisi.Add(avviso);
        return _r;
    }

    Func<T, JsonElement, Task<string?>> RichiestaPresente<T>(Func<T, Guid> incidente, CancellationToken ct) =>
        async (x, _) => await Richiesta(incidente(x), ct) is null ? $"richiesta {incidente(x)} non presente" : null;

    async Task<Incident?> Richiesta(Guid id, CancellationToken ct) => await db.Incidenti.FindAsync([id], ct);

    async Task<List<JsonElement>> Leggi(string entitySet, string query, CancellationToken ct)
    {
        var l = new List<JsonElement>();
        await foreach (var e in crm.Leggi(entitySet, query, ct)) l.Add(e);
        _r[entitySet].Letti = l.Count;
        return l;
    }

    /// <summary>Upsert generico: valida, poi crea o sovrascrive tutti i campi (SetValues). Record non validi = scartati.</summary>
    async Task Importa<T>(string entitySet, string query, DbSet<T> set, Func<JsonElement, T?> mappa,
        Func<T, JsonElement, Task<string?>> valida, CancellationToken ct,
        Action<T, T>? conserva = null, Action<T>? creato = null, List<JsonElement>? dati = null,
        HashSet<Guid>? visti = null, bool segnala = true) where T : class
    {
        var c = _r[entitySet];
        var letti = dati ?? await Leggi(entitySet, query, ct);
        c.Letti = letti.Count;
        visti ??= [];
        foreach (var e in letti)
        {
            T? nuovo;
            try { nuovo = mappa(e); }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                c.Scartati.Add((IdGrezzo(e), $"non leggibile: {ex.Message}"));
                continue;
            }
            if (nuovo is null) continue; // escluso di proposito (es. famiglie di prodotti)
            var id = (Guid)db.Entry(nuovo).Property("Id").CurrentValue!;
            visti.Add(id);
            if (await valida(nuovo, e) is { } motivo) { c.Scartati.Add((id, motivo)); continue; }

            var esistente = await set.FindAsync([id], ct);
            if (esistente is null) { set.Add(nuovo); c.Creati++; creato?.Invoke(nuovo); continue; }
            if (db.Entry(esistente).Property("LegacyCrmId").CurrentValue is null)
            {
                c.Scartati.Add((id, "esiste già un record creato nel nuovo sistema con lo stesso Id"));
                continue;
            }
            conserva?.Invoke(esistente, nuovo);
            var entry = db.Entry(esistente);
            entry.CurrentValues.SetValues(nuovo);
            if (entry.State == EntityState.Modified) c.Aggiornati++;
        }
        await Salva(ct);
        if (segnala) await SegnalaSoloNelNuovoDb(entitySet, set, visti, ct);
    }

    async Task ImportaNote(CancellationToken ct)
    {
        const string es = "annotations";
        var c = _r[es];
        var letti = await Leggi(es, "$filter=objecttypecode eq 'incident'", ct);
        var visti = new HashSet<Guid>();
        foreach (var e in letti)
        {
            Attivita nota; NotaFile? file;
            try { (nota, file) = Mappatura.NotaDa(e); }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                c.Scartati.Add((IdGrezzo(e), $"non leggibile: {ex.Message}"));
                continue;
            }
            visti.Add(nota.Id);
            var richiesta = await Richiesta(nota.IncidentId, ct);
            if (richiesta is null) { c.Scartati.Add((nota.Id, $"richiesta {nota.IncidentId} non presente")); continue; }

            var esistente = await db.Attivita.Include(a => a.Allegati).SingleOrDefaultAsync(a => a.Id == nota.Id, ct)
                            ?? db.Attivita.Local.SingleOrDefault(a => a.Id == nota.Id);
            if (esistente is null) { db.Attivita.Add(nota); esistente = nota; c.Creati++; }
            else if (esistente.Origine != OrigineAttivita.ImportCrm) { c.Scartati.Add((nota.Id, "attività non importata con lo stesso Id")); continue; }
            else
            {
                var entry = db.Entry(esistente);
                entry.CurrentValues.SetValues(nota);
                if (entry.State == EntityState.Modified) c.Aggiornati++;
            }

            if (file is null) continue;
            var ticket = richiesta.TicketNumberCrm ?? RichiesteContract.TicketNumber(richiesta);
            var percorso = FileSystemAllegatoStorage.PercorsoNotaCrm(ticket, nota.Id, file.NomeFile);
            if (!prova && !storage.Esiste(percorso, file.Contenuto.LongLength))
                await storage.Sovrascrivi(percorso, new MemoryStream(file.Contenuto), ct);
            var all = esistente.Allegati.FirstOrDefault();
            if (all is null)
                esistente.Allegati.Add(new AttivitaAllegato
                {
                    AttivitaId = esistente.Id, NomeFile = file.NomeFile, Mime = file.Mime, Percorso = percorso, Dimensione = file.Contenuto.LongLength,
                });
            else { all.NomeFile = file.NomeFile; all.Mime = file.Mime; all.Percorso = percorso; all.Dimensione = file.Contenuto.LongLength; }
        }
        await Salva(ct);
        var importate = await db.Attivita.Where(a => a.Origine == OrigineAttivita.ImportCrm && a.Tipo == TipoAttivita.Nota && a.LegacyCrmId != null)
            .Select(a => a.Id).ToListAsync(ct);
        _r.SoloNelNuovoDb.AddRange(importate.Where(id => !visti.Contains(id)).Select(id => (es, id)));
    }

    async Task SegnalaSoloNelNuovoDb<T>(string entitySet, DbSet<T> set, HashSet<Guid> visti, CancellationToken ct) where T : class
    {
        var importati = await set.Where(x => EF.Property<Guid?>(x, "LegacyCrmId") != null).Select(x => EF.Property<Guid>(x, "Id")).ToListAsync(ct);
        _r.SoloNelNuovoDb.AddRange(importati.Where(id => !visti.Contains(id)).Select(id => (entitySet, id)));
    }

    async Task Salva(CancellationToken ct) { if (!prova) await db.SaveChangesAsync(ct); }

    static Guid? Gid(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String && Guid.TryParse(v.GetString(), out var g) ? g : null;

    static Guid IdGrezzo(JsonElement e)
    {
        foreach (var p in e.EnumerateObject())
            if (p.Name.EndsWith("id", StringComparison.Ordinal) && !p.Name.StartsWith('_') && Guid.TryParse(p.Value.ToString(), out var g)) return g;
        return Guid.Empty;
    }
}
