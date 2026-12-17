using System.Globalization;
using System.Net;
using System.Text;
using Aspose.Words;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.Richieste;

namespace Inlinea.AssoAste.Backend.Features.Contratto;

/// <summary>
/// Segnaposto del contratto (stesso formato e motore dei modelli email) e generazione del PDF sulla carta intestata fissa.
/// Il testo lo modifica lo staff; intestazione, piè di pagina e margini stanno in Modelli/CartaIntestata.docx.
/// </summary>
public static class ModelloContratto
{
    public const string Codice = "contratto";
    static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    static readonly IncidentRiga[] RigheEsempio =
    [
        new() { Nome = "Analisi preliminare della procedura", Prezzo = 300m, AliquotaIva = 22m },
        new() { Nome = "Bollo digitale", Prezzo = 16m, AliquotaIva = 0m },
    ];

    static CampoEmail T(string k, string e, string esempio, bool o = false) => new(k, e, TipoCampo.Testo, esempio, o);
    static CampoEmail B(string k, string e, Func<ContestoEmail, string> html, bool o = false) => new(k, e, TipoCampo.Blocco, "", o, html);

    /// <summary>I blocchi leggono le righe della richiesta (o quelle di esempio): per l'editor contano solo chiavi ed etichette.</summary>
    public static IReadOnlyList<CampoEmail> Campi(Incident? i = null)
    {
        var r = i?.Righe ?? (IReadOnlyList<IncidentRiga>)RigheEsempio;
        var t = ContrattoService.Calcola(r, i?.Sconto ?? 0);
        return
        [
            T("Cliente.Nominativo", "Cliente (nome e cognome o ragione sociale)", "Mario Rossi", o: true),
            T("Cliente.CodiceFiscale", "Codice fiscale", "RSSMRA80A01E625X"),
            T("Cliente.PartitaIva", "Partita IVA", "01234567890"),
            T("Cliente.Indirizzo", "Indirizzo di fatturazione", "Via Roma 1, 57100 Livorno (LI)"),
            T("Cliente.Email", "Email del cliente", "mario.rossi@example.com"),
            T("Richiesta.Ticket", "Numero pratica", "CAS-02066-A1B2C3"),
            T("Richiesta.Procedura", "Procedura (numero/anno)", "123/2026"),
            T("Richiesta.Lotto", "Lotto", "1"),
            T("Data", "Data del contratto", "19/11/2026", o: true),
            T("Totale.Sconto", "Sconto sulla richiesta", Euro(t.Sconto)),
            T("Totale.Imponibile", "Totale imponibile", Euro(t.Imponibile)),
            T("Totale.Iva", "Totale IVA", Euro(t.Iva)),
            T("Totale", "Totale da pagare", Euro(t.Totale)),
            B("Blocco.Servizi", "Tabella servizi e totali", _ => Tabella(r, t), o: true),
            // Ancore DocuSign (testo bianco): la busta posiziona lì firma e campo di pagamento.
            B("Firma.Cliente", "Firma del cliente (DocuSign)", _ => Ancora("/f/"), o: true),
            B("Firma.Pagamento", "Pagamento con carta (DocuSign)", _ => Ancora("/p/")),
        ];
    }

    /// <summary>Valori di esempio: per l'anteprima del modello senza una richiesta.</summary>
    public static ContestoEmail Esempio() => CatalogoEmail.Esempio(Campi());

    public static string Euro(decimal v) => "€ " + v.ToString("N2", It);

    static string Ancora(string testo) => $"<p style=\"text-align:right;color:#ffffff\">{testo}</p>";

    static string Tabella(IReadOnlyList<IncidentRiga> righe, Totali t)
    {
        const string cella = "border:1px solid #999999;padding:4px 6px;";
        const string num = cella + "text-align:right;";
        var sb = new StringBuilder("<table style=\"width:100%;border-collapse:collapse\">");
        sb.Append($"<tr><th style=\"{cella}text-align:left\">Servizio</th><th style=\"{num}\">Quantità</th><th style=\"{num}\">Importo</th>" +
                  $"<th style=\"{num}\">IVA</th><th style=\"{num}\">Totale IVA inclusa</th></tr>");
        foreach (var r in righe.OrderByDescending(r => r.Prezzo))
        {
            var sconto = r.Sconto > 0 ? $" (sconto {r.Sconto.ToString("0.##", It)}%)" : "";
            var netto = ContrattoService.Netto(r);
            // Stesso arrotondamento per riga di Calcola, prima dello sconto sulla richiesta (che resta nella riga Sconto).
            var ivato = netto + Math.Round(netto * r.AliquotaIva / 100m, 2, MidpointRounding.AwayFromZero);
            sb.Append($"<tr><td style=\"{cella}\">{WebUtility.HtmlEncode(r.Nome)}{sconto}</td><td style=\"{num}\">{r.Quantita}</td>" +
                      $"<td style=\"{num}\">{Euro(netto)}</td><td style=\"{num}\">{r.AliquotaIva.ToString("0.##", It)}%</td><td style=\"{num}\">{Euro(ivato)}</td></tr>");
        }
        var totali = new List<(string, decimal, bool)> { ("Totale imponibile", t.Imponibile, false), ("IVA", t.Iva, false), ("Totale", t.Totale, true) };
        if (t.Sconto > 0) totali.Insert(0, ("Sconto", -t.Sconto, false));
        foreach (var (etichetta, valore, grassetto) in totali)
        {
            var (a, b) = grassetto ? ("<strong>", "</strong>") : ("", "");
            sb.Append($"<tr><td style=\"{cella}\" colspan=\"4\">{a}{etichetta}{b}</td><td style=\"{num}\">{a}{Euro(valore)}{b}</td></tr>");
        }
        return sb.Append("</table>").ToString();
    }

    /// <summary>Valori dei segnaposto di testo per una richiesta: fatturazione se c'è, altrimenti contatto.</summary>
    public static ContestoEmail Contesto(Incident i)
    {
        var f = i.Fatturazione;
        var c = i.Contatto;
        var t = ContrattoService.Calcola(i);
        static string? Primo(string? a, string? b) => string.IsNullOrWhiteSpace(a) ? b : a;
        var indirizzo = string.IsNullOrWhiteSpace(f?.Indirizzo)
            ? Indirizzo(c?.Indirizzo, c?.Cap, c?.Comune, c?.Provincia)
            : Indirizzo(f.Indirizzo, f.Cap, f.Comune, f.Provincia);
        var valori = new Dictionary<string, string?>
        {
            ["Cliente.Nominativo"] = Nominativo(i),
            ["Cliente.CodiceFiscale"] = Primo(f?.CodiceFiscale, c?.CodiceFiscale),
            ["Cliente.PartitaIva"] = Primo(f?.PartitaIva, c?.PartitaIva),
            ["Cliente.Indirizzo"] = indirizzo,
            ["Cliente.Email"] = c?.Email,
            ["Richiesta.Ticket"] = RichiesteContract.TicketNumber(i),
            ["Richiesta.Procedura"] = string.IsNullOrWhiteSpace(i.AnnoProcedura) ? i.NumeroProcedura : $"{i.NumeroProcedura}/{i.AnnoProcedura}",
            ["Richiesta.Lotto"] = i.Lotto,
            ["Data"] = DateTime.Now.ToString("dd/MM/yyyy", It),
            ["Totale.Sconto"] = Euro(t.Sconto),
            ["Totale.Imponibile"] = Euro(t.Imponibile),
            ["Totale.Iva"] = Euro(t.Iva),
            ["Totale"] = Euro(t.Totale),
        };
        return new ContestoEmail(valori, new Dictionary<string, IReadOnlyList<RigaElenco>>(), i.Id);
    }

    static string Indirizzo(string? via, string? cap, string? comune, string? prov)
    {
        var luogo = $"{cap} {comune}".Trim() + (string.IsNullOrWhiteSpace(prov) ? "" : $" ({prov})");
        return string.Join(", ", new[] { via, luogo }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    public static string Nominativo(Incident i)
    {
        var f = i.Fatturazione;
        var c = i.Contatto;
        if (!string.IsNullOrWhiteSpace(f?.RagioneSociale)) return f.RagioneSociale;
        var nome = $"{f?.Nome ?? c?.Nome} {f?.Cognome ?? c?.Cognome}".Trim();
        return nome.Length > 0 ? nome : c?.RagioneSociale ?? "";
    }

    /// <summary>Corpo compilato (HTML) dentro la carta intestata, salvato in PDF.</summary>
    public static byte[] Pdf(string html, string cartaIntestata)
    {
        var doc = new Document(cartaIntestata);
        // Titoli dell'editor (h2/h3) come nel Modulo Ordine originale: neri e in grassetto, il titolo principale centrato.
        foreach (var (id, size) in new[] { (StyleIdentifier.Heading2, 12), (StyleIdentifier.Heading3, 10) })
        {
            var s = doc.Styles[id];
            s.Font.Name = "Aptos";
            s.Font.Size = size;
            s.Font.Bold = true;
            s.Font.Color = System.Drawing.Color.Black;
            s.ParagraphFormat.SpaceBefore = 12;
            s.ParagraphFormat.SpaceAfter = 6;
        }
        doc.Styles[StyleIdentifier.Heading2].ParagraphFormat.Alignment = ParagraphAlignment.Center;
        var b = new DocumentBuilder(doc);
        b.MoveToDocumentEnd();
        b.Font.Name = "Aptos"; // carattere del Modulo Ordine originale
        b.Font.Size = 10;
        b.InsertHtml(html, true);
        using var ms = new MemoryStream();
        doc.Save(ms, SaveFormat.Pdf);
        return ms.ToArray();
    }
}
