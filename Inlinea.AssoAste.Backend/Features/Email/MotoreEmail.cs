using System.Net;
using System.Text.RegularExpressions;
using Ganss.Xss;

namespace Inlinea.AssoAste.Backend.Features.Email;

public record EmailComposta(
    string MittenteIndirizzo, string? MittenteNome, string? RispondiA,
    IReadOnlyList<string> A, IReadOnlyList<string> Cc, IReadOnlyList<string> Ccn,
    string Oggetto, string Html, string Testo);

/// <summary>Parte pura dei modelli email: validazione, sanificazione, sostituzione dei segnaposto, impaginazione.</summary>
public static partial class MotoreEmail
{
    [GeneratedRegex(@"\{\{([A-Za-z0-9_.]+)\}\}")] private static partial Regex Segnaposto();
    // "/" finale come terminatore: senza, un segnaposto seguito da ".", lettere o un altro segnaposto si allungherebbe.
    [GeneratedRegex(@"https://segnaposto\.invalid/([A-Za-z0-9_.]+)/")] private static partial Regex SegnapostoProtetto();

    static IEnumerable<string> Chiavi(string? s) => s is null ? [] : Segnaposto().Matches(s).Select(m => m.Groups[1].Value);

    static IEnumerable<string?> Tutto(TestoEmail t) => [t.MittenteIndirizzo, t.MittenteNome, t.RispondiA, t.A, t.Cc, t.Ccn, t.Oggetto, t.Corpo];

    /// <summary>Messaggi leggibili per lo staff; lista vuota = modello valido.</summary>
    public static IReadOnlyList<string> Valida(DefinizioneEmail d, TestoEmail t)
    {
        var errori = new List<string>();
        if (string.IsNullOrWhiteSpace(t.Oggetto)) errori.Add("L'oggetto è obbligatorio.");
        if (string.IsNullOrWhiteSpace(t.A)) errori.Add("Il destinatario (A) è obbligatorio.");
        if (string.IsNullOrWhiteSpace(t.MittenteIndirizzo)) errori.Add("L'indirizzo del mittente è obbligatorio.");
        errori.AddRange(ValidaCampi(d.Campi, Tutto(t)));
        // Indirizzi scritti a mano (i segnaposto si controllano all'invio): un indirizzo sbagliato romperebbe ogni invio del modello.
        foreach (var (nome, valore) in Indirizzabili(t))
            foreach (var x in Indirizzi(valore).Where(x => !Segnaposto().IsMatch(x) && !IndirizzoValido(x)))
                errori.Add($"Indirizzo «{x}» non valido nel campo {nome}.");
        return errori;
    }

    /// <summary>Segnaposto sconosciuti e obbligatori mancanti nei testi dati (anche per i documenti, es. il contratto).</summary>
    public static IEnumerable<string> ValidaCampi(IReadOnlyList<CampoEmail> campi, IEnumerable<string?> testi)
    {
        var usate = testi.SelectMany(Chiavi).ToHashSet();
        var note = campi.Select(c => c.Chiave).ToHashSet();
        return usate.Where(k => !note.Contains(k)).Select(k => $"Il campo «{k}» non esiste per questo modello.")
            .Concat(campi.Where(c => c.Obbligatorio && !usate.Contains(c.Chiave)).Select(c => $"Manca il campo obbligatorio «{c.Etichetta}»."))
            .ToList();
    }

    static IEnumerable<(string Nome, string? Valore)> Indirizzabili(TestoEmail t) =>
        [("Mittente", t.MittenteIndirizzo), ("Rispondi a", t.RispondiA), ("A", t.A), ("Cc", t.Cc), ("Ccn", t.Ccn)];

    public static bool IndirizzoValido(string s) => MimeKit.MailboxAddress.TryParse(s, out var m) && m.Address.Contains('@');

    static readonly HtmlSanitizer Sanitizer = CreaSanitizer();

    static HtmlSanitizer CreaSanitizer()
    {
        var s = new HtmlSanitizer();
        s.AllowedTags.Clear();
        foreach (var t in new[] { "p", "br", "strong", "b", "em", "i", "u", "ul", "ol", "li", "a", "h2", "h3", "hr", "small", "table", "tbody", "tr", "td", "th", "span" })
            s.AllowedTags.Add(t);
        s.AllowedAttributes.Clear();
        foreach (var a in new[] { "href", "target", "style" }) s.AllowedAttributes.Add(a);
        s.AllowedSchemes.Clear();
        foreach (var sc in new[] { "http", "https", "mailto" }) s.AllowedSchemes.Add(sc);
        return s;
    }

    /// <summary>Ripulisce l'HTML dell'editor; i segnaposto (anche dentro href) sopravvivono perché passano come URL fittizi.</summary>
    public static string Sanifica(string html)
    {
        var protetto = Segnaposto().Replace(html, m => "https://segnaposto.invalid/" + m.Groups[1].Value + "/");
        return SegnapostoProtetto().Replace(Sanitizer.Sanitize(protetto), m => "{{" + m.Groups[1].Value + "}}");
    }

    public static EmailComposta Componi(DefinizioneEmail d, TestoEmail t, ContestoEmail c)
    {
        var campi = d.Campi.ToDictionary(x => x.Chiave);
        string Valore(string k) => c.Valori.TryGetValue(k, out var v) ? v ?? "" : "";

        foreach (var k in Tutto(t).SelectMany(Chiavi).Distinct())
            if (campi.TryGetValue(k, out var campo) && campo.Obbligatorio && campo.Tipo != TipoCampo.Blocco && string.IsNullOrWhiteSpace(Valore(k)))
                throw new InvalidOperationException($"Campo obbligatorio «{campo.Etichetta}» senza valore per il modello «{d.Codice}».");

        // Testo semplice (oggetto, indirizzi): valore grezzo, blocchi esclusi. Una sola passata: un valore con "{{…}}" resta letterale.
        string InTesto(string? s) => s is null ? "" : Segnaposto().Replace(s, m =>
            campi.TryGetValue(m.Groups[1].Value, out var x) && x.Tipo != TipoCampo.Blocco ? Valore(x.Chiave) : "");

        var corpo = CompilaCorpo(d.Campi, t.Corpo, c);
        var oggetto = InTesto(t.Oggetto).Trim();
        var html = d.Impaginazione switch
        {
            Impaginazione.Cliente => Layout("cliente.html").Replace("{titolo}", WebUtility.HtmlEncode(oggetto)).Replace("{logo}", Logo.Value).Replace("{body}", corpo),
            Impaginazione.Interna => Layout("interna.html").Replace("{logo}", Logo.Value).Replace("{body}", corpo),
            _ => corpo,
        };

        var e = new EmailComposta(
            InTesto(t.MittenteIndirizzo).Trim(), NullSeVuoto(InTesto(t.MittenteNome)), NullSeVuoto(InTesto(t.RispondiA)),
            Indirizzi(InTesto(t.A)), Indirizzi(InTesto(t.Cc)), Indirizzi(InTesto(t.Ccn)),
            oggetto, html, InTestoSemplice(corpo));
        foreach (var (nome, lista) in new[] { ("Mittente", (IEnumerable<string>)[e.MittenteIndirizzo]), ("Rispondi a", e.RispondiA is { } r ? [r] : []), ("A", e.A), ("Cc", e.Cc), ("Ccn", e.Ccn) })
            if (lista.FirstOrDefault(x => !IndirizzoValido(x)) is { } errato)
                throw new InvalidOperationException($"Indirizzo «{errato}» non valido nel campo {nome} del modello «{d.Codice}».");
        return e;
    }

    /// <summary>Sostituisce i segnaposto di un corpo HTML: testi con escape, blocchi come HTML. Un blocco da solo nel paragrafo lo sostituisce.</summary>
    public static string CompilaCorpo(IReadOnlyList<CampoEmail> campi, string corpo, ContestoEmail c)
    {
        var perChiave = campi.ToDictionary(x => x.Chiave);
        string Valore(string k) => c.Valori.TryGetValue(k, out var v) ? v ?? "" : "";
        var blocchi = campi.Where(x => x.Tipo == TipoCampo.Blocco).Select(x => Regex.Escape(x.Chiave)).ToList();
        if (blocchi.Count > 0) corpo = Regex.Replace(corpo, @"<p>\s*(\{\{(?:" + string.Join("|", blocchi) + @")\}\})\s*</p>", "$1");
        return Segnaposto().Replace(corpo, m => perChiave.TryGetValue(m.Groups[1].Value, out var x) ? x.Tipo switch
        {
            TipoCampo.Blocco => x.Blocco!(c),
            TipoCampo.Testo => WebUtility.HtmlEncode(Valore(x.Chiave)).Replace("\r\n", "\n").Replace("\n", "<br>"),
            _ => WebUtility.HtmlEncode(Valore(x.Chiave)),
        } : "");
    }

    static string? NullSeVuoto(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static IReadOnlyList<string> Indirizzi(string? s) =>
        (s ?? "").Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string InTestoSemplice(string html)
    {
        var s = Regex.Replace(html, @"<a\s[^>]*href=""([^""]*)""[^>]*>(.*?)</a>", m =>
            m.Groups[2].Value == m.Groups[1].Value ? m.Groups[1].Value : $"{m.Groups[2].Value} ({m.Groups[1].Value})",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        s = Regex.Replace(s, @"<br\s*/?>|</(p|li|tr|h2|h3|ul|ol|div|table)>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<li[^>]*>", "- ", RegexOptions.IgnoreCase);
        s = WebUtility.HtmlDecode(Regex.Replace(s, "<[^>]+>", ""));
        return string.Join("\n", s.Split('\n').Select(r => r.Trim()).Where(r => r.Length > 0));
    }

    static readonly Dictionary<string, string> Cache = [];

    static string Layout(string nome)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(nome, out var t)) return t;
            using var s = typeof(MotoreEmail).Assembly.GetManifestResourceStream("Impaginazioni." + nome)
                ?? throw new InvalidOperationException($"Impaginazione {nome} mancante.");
            return Cache[nome] = new StreamReader(s).ReadToEnd();
        }
    }

    static readonly Lazy<string> Logo = new(() =>
    {
        using var s = typeof(MotoreEmail).Assembly.GetManifestResourceStream("Impaginazioni.logo_email.jpg");
        if (s is null) return "";
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
    });
}
