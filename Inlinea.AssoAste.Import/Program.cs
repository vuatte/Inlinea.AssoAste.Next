using System.Text;
using Microsoft.Extensions.Configuration;

namespace Inlinea.AssoAste.Import;

public static class Program
{
    // Entità del CRM coinvolte nell'import (logical name).
    static readonly string[] EntitaScopri =
        ["product", "productpricelevel", "contact", "incident", "var_case_product", "var_preistruttoria", "var_offerente", "annotation"];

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

        Console.Error.WriteLine("Import non ancora disponibile: per ora solo --scopri.");
        return 1;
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
        sb.AppendLine("\n## products (productid, name)");
        await foreach (var p in crm.Leggi("products", "$select=productid,name", default))
            sb.AppendLine($"{p.GetProperty("productid").GetString()}\t{p.GetProperty("name").GetString()}");

        var file = Path.GetFullPath($"scopri-{host}.txt");
        await File.WriteAllTextAsync(file, sb.ToString());
        Console.WriteLine($"Metadati scritti in {file}");
        return 0;
    }
}
