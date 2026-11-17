using System.Text;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Inlinea.AssoAste.Import;

public static class Program
{
    // Entità del CRM coinvolte nell'import (logical name).
    static readonly string[] EntitaScopri =
        ["product", "productpricelevel", "contact", "account", "incident", "var_case_product", "var_preistruttoria", "var_offerente", "annotation"];

    public static async Task<int> Main(string[] args)
    {
        var opz = Opzioni.Leggi(args, out var errore);
        if (opz is null)
        {
            Console.Error.WriteLine(errore);
            Console.Error.WriteLine("Uso: dotnet run --project Inlinea.AssoAste.Import -- --crm https://<org>.crm4.dynamics.com [--prova] [--scopri]");
            return 2;
        }

        var cfg = new ConfigurationBuilder().AddUserSecrets(typeof(Program).Assembly).AddEnvironmentVariables().Build();

        // Protezione: un host diverso dalla sandbox configurata va confermato a mano, PRIMA di qualunque chiamata al CRM.
        if (Opzioni.RichiedeConferma(opz.Crm, cfg["Crm:SandboxHost"]))
        {
            Console.Write($"ATTENZIONE: {opz.Crm.Host} non è la sandbox configurata (Crm:SandboxHost). Per continuare digita l'host: ");
            if (!string.Equals(Console.ReadLine()?.Trim(), opz.Crm.Host, StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("Conferma non valida: nessuna operazione eseguita.");
                return 2;
            }
        }

        string Segreto(string k) => cfg[k] is { Length: > 0 } v ? v : throw new InvalidOperationException($"Manca {k} negli user-secrets (vedi scripts/imposta-segreti-crm.ps1).");
        using var http = new HttpClient { BaseAddress = new Uri(opz.Crm.GetLeftPart(UriPartial.Authority) + "/") };
        using var httpToken = new HttpClient();
        var crm = new CrmClient(http, CrmClient.TokenClientCredentials(httpToken, Segreto("Crm:TenantId"), Segreto("Crm:ClientId"), Segreto("Crm:ClientSecret"), opz.Crm));

        if (opz.Scopri) return await Scopri(crm, opz.Crm.Host);

        // Radice allegati: --allegati <cartella> oppure Allegati:Root; obbligatoria (deve essere la stessa cartella del sito).
        var iAll = Array.IndexOf(args, "--allegati");
        var radice = iAll >= 0 && iAll + 1 < args.Length ? args[iAll + 1] : cfg["Allegati:Root"];
        if (string.IsNullOrWhiteSpace(radice) || !Path.IsPathRooted(radice))
        {
            Console.Error.WriteLine("Serve la radice assoluta degli allegati: --allegati <cartella> oppure Allegati:Root negli user-secrets.");
            return 2;
        }

        var opzDb = new DbContextOptionsBuilder<AssoAsteDbContext>().UseSqlServer(Segreto("ConnectionStrings:AssoAste")).Options;
        await using var db = new AssoAsteDbContext(opzDb);
        Console.WriteLine($"Import da {opz.Crm.Host} verso {db.Database.GetDbConnection().DataSource}/{db.Database.GetDbConnection().Database}, allegati in {radice}{(opz.Prova ? " — MODALITÀ PROVA: nessuna scrittura" : "")}");
        try
        {
            var r = await new Importatore(db, crm, new FileSystemAllegatoStorage(radice), opz.Crm, opz.Prova).Esegui(default);
            Console.WriteLine(r);
            return r.HaErrori ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex); // messaggio e stack: lo strumento è per sviluppatori
            return 1;
        }
    }

    /// <summary>Scrive SOLO nomi e tipi dei campi (metadati), i ticketnumber di esempio e il catalogo prodotti: nessun dato personale.</summary>
    static async Task<int> Scopri(IFonteCrm crm, string host)
    {
        var sb = new StringBuilder($"# Metadati CRM {host} — {DateTime.Now:yyyy-MM-dd HH:mm}\n");
        foreach (var entita in EntitaScopri)
        {
            sb.AppendLine($"\n## {entita}");
            await foreach (var a in crm.Leggi($"EntityDefinitions(LogicalName='{entita}')/Attributes", "$select=LogicalName,AttributeType", default))
                sb.AppendLine($"{a.GetProperty("LogicalName").GetString()}\t{a.GetProperty("AttributeType").GetString()}");
        }
        sb.AppendLine("\n## ticketnumber (5 esempi)");
        var n = 0;
        await foreach (var i in crm.Leggi("incidents", "$select=ticketnumber&$top=5", default))
            if (n++ < 5) sb.AppendLine(i.GetProperty("ticketnumber").GetString());
        sb.AppendLine("\n## products (productid, name, famiglia, productstructure, price)");
        await foreach (var p in crm.Leggi("products", "$select=productid,name,_parentproductid_value,productstructure,price", default))
            sb.AppendLine($"{p.GetProperty("productid").GetString()}\t{p.GetProperty("name").GetString()}\t{Testo(p, "_parentproductid_value")}\t{Testo(p, "productstructure")}\t{Testo(p, "price")}");
        sb.AppendLine("\n## incident var_tipopacchetto (valore = etichetta, conteggio)");
        var tipi = new Dictionary<string, int>();
        await foreach (var i in crm.Leggi("incidents", "$select=var_tipopacchetto", default))
        {
            var k = $"{Testo(i, "var_tipopacchetto")} = {Testo(i, "var_tipopacchetto@OData.Community.Display.V1.FormattedValue")}";
            tipi[k] = tipi.GetValueOrDefault(k) + 1;
        }
        foreach (var (k, v) in tipi) sb.AppendLine($"{k}\t{v}");
        sb.AppendLine("\n## incident: tipo del cliente (_customerid_value), conteggio");
        var clienti = new Dictionary<string, int>();
        await foreach (var i in crm.Leggi("incidents", "$select=_customerid_value", default))
        {
            var k = Testo(i, "_customerid_value@Microsoft.Dynamics.CRM.lookuplogicalname");
            clienti[k] = clienti.GetValueOrDefault(k) + 1;
        }
        foreach (var (k, v) in clienti) sb.AppendLine($"{k}\t{v}");

        static string Testo(System.Text.Json.JsonElement e, string p) =>
            e.TryGetProperty(p, out var v) && v.ValueKind != System.Text.Json.JsonValueKind.Null ? v.ToString() : "-";

        var file = Path.GetFullPath($"scopri-{host}.txt");
        await File.WriteAllTextAsync(file, sb.ToString());
        Console.WriteLine($"Metadati scritti in {file}");
        return 0;
    }
}
