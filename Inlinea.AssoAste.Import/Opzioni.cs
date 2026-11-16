namespace Inlinea.AssoAste.Import;

/// <summary>Argomenti da riga di comando. --crm è obbligatorio e senza valore predefinito: niente produzione per sbaglio.</summary>
public record Opzioni(Uri Crm, bool Prova, bool Scopri)
{
    public static Opzioni? Leggi(string[] args, out string? errore)
    {
        errore = null;
        var i = Array.IndexOf(args, "--crm");
        if (i < 0 || i + 1 >= args.Length)
        {
            errore = "Manca --crm <url dell'organizzazione CRM>, es. --crm https://org.crm4.dynamics.com";
            return null;
        }
        if (!Uri.TryCreate(args[i + 1], UriKind.Absolute, out var crm) || crm.Scheme != Uri.UriSchemeHttps)
        {
            errore = "--crm deve essere un URL https assoluto.";
            return null;
        }
        return new Opzioni(crm, args.Contains("--prova"), args.Contains("--scopri"));
    }

    /// <summary>True se l'host non è la sandbox configurata (Crm:SandboxHost): serve la conferma esplicita.</summary>
    public static bool RichiedeConferma(Uri crm, string? sandboxHost) =>
        string.IsNullOrWhiteSpace(sandboxHost) || !string.Equals(crm.Host, sandboxHost.Trim(), StringComparison.OrdinalIgnoreCase);
}
