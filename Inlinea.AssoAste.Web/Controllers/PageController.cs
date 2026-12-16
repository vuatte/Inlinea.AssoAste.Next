using System.Globalization;
using System.Security.Claims;
using Inlinea.AssoAste.Code;
using Inlinea.AssoAste.Services;
using Microsoft.AspNetCore.Mvc;

namespace Inlinea.AssoAste.Controllers;

/// <summary>Pagine statiche del sito (testi e SEO identici al PageController legacy). Preferenze e ricerca: fasi successive.</summary>
public class PageController(IAccountSito account, ILogger<PageController> log) : Controller
{
    static readonly Dictionary<string, string> EsitiPagamento = new()
    {
        ["completato"] = "Pagamento ricevuto: riceverà a breve la conferma.",
        ["annullato"] = "Pagamento non completato. Può riprovare dalla sua area riservata.",
        ["gia-pagato"] = "Questa pratica risulta già pagata.",
        ["firma-non-disponibile"] = "Il contratto non è più disponibile per la firma: potrebbe essere già firmato o annullato. Per assistenza contatti AssoAste.",
    };

    [Route("contrattofirmato")]
    public async Task<IActionResult> ContratoFirmato(Guid? pratica, [FromQuery(Name = "event")] string? evento, CancellationToken ct)
    {
        ViewBag.Page = "ContratoFirmato";
        // DocuSign torna qui per ogni esito (cancel, decline, ...): "firmato" e "Paga ora" solo a firma completata.
        var firmato = string.Equals(evento, "signing_complete", StringComparison.OrdinalIgnoreCase);
        const string Riprova = "dal pulsante nell'email ricevuta o dalla sua area riservata";
        (ViewBag.Firmato, ViewBag.Titolo, ViewBag.Messaggio) = evento?.ToLowerInvariant() switch
        {
            "signing_complete" => (true, "Contratto firmato", "Il tuo contratto è stato firmato correttamente. Riceverai una copia via e-mail con tutti i dettagli. Il nostro team è a tua disposizione per qualsiasi necessità."),
            "cancel" => (false, "Firma non completata", $"Il contratto non è stato firmato. Può riprendere la firma quando vuole {Riprova}."),
            "decline" => (false, "Firma rifiutata", "Ha rifiutato di firmare il contratto. Se si tratta di un errore o desidera chiarimenti, contatti AssoAste."),
            "session_timeout" or "ttl_expired" => (false, "Sessione di firma scaduta", $"La sessione di firma è scaduta prima del completamento. Può firmare di nuovo {Riprova}."),
            _ => (false, "Firma non completata", $"Non risulta che la firma sia stata completata. Può riprovare {Riprova}; per assistenza contatti AssoAste."),
        };
        // Il link compare solo se la pratica è tra quelle dell'utente autenticato: l'id da solo non basta.
        if (pratica is { } id && User.Identity?.IsAuthenticated == true && firmato)
        {
            try
            {
                var utente = int.Parse(User.FindFirstValue(SessioneSito.ClaimId)!, CultureInfo.InvariantCulture);
                ViewBag.UrlPagamento = (await account.Pratiche(utente, ct)).FirstOrDefault(p => p.Id == id)?.UrlPagamento;
            }
            catch (BackendSitoException e) { log.LogError("contrattofirmato: lettura pratiche non riuscita: {Motivo}", e.Message); }
        }
        return View();
    }

    [Route("pagamento")]
    public IActionResult Pagamento(string? esito)
    {
        ViewBag.Page = "Pagamento";
        // Solo gli esiti noti: il valore ricevuto non finisce mai nella pagina.
        ViewBag.Messaggio = esito is not null && EsitiPagamento.TryGetValue(esito, out var m)
            ? m : "Il pagamento non è disponibile per questa pratica. Per assistenza contatti AssoAste.";
        return View();
    }

    [Route("la-nostra-storia")]
    public IActionResult LaNostraStoria()
    {
        ViewBag.Menu = "ChiSiamo";
        ViewBag.Page = "LaNostraStoria";
        ViewBag.SeoTitle = "La nostra storia – Consulenza e supporto strategico";
        ViewBag.SeoDescription = "Asso Aste combina competenze legali, tecniche e fiscali per supportarti in acquisti e vendite immobiliari, private o giudiziarie, e in operazioni aziendali.";
        ViewBag.SeoKeyWords = "";
        return View();
    }

    [Route("il-nostro-metodo")]
    public IActionResult IlNostroMetodo()
    {
        ViewBag.Menu = "ChiSiamo";
        ViewBag.Page = "IlNostroMetodo";
        ViewBag.SeoTitle = "La nostra storia - Scopri il nostro metodo ";
        ViewBag.SeoDescription = "Il metodo Asso Aste combina processi strutturati, strategie personalizzate e supporto legale, tecnico e fiscale per risultati chiari e sicuri.";
        ViewBag.SeoKeyWords = "";
        return View();
    }

    [Route("perche-sceglierci")]
    public IActionResult PercheSceglierci()
    {
        ViewBag.Menu = "ChiSiamo";
        ViewBag.Page = "PercheSceglierci";
        ViewBag.SeoTitle = "Competenze multidisciplinari - Asso Aste";
        ViewBag.SeoDescription = "Asso Aste offre supporto legale, tecnico e fiscale per vendite e acquisti sicuri, ottimizzando tempi e risultati.";
        ViewBag.SeoKeyWords = "";
        return View();
    }

    [Route("cookie-policy")]
    public IActionResult CookiePolicy()
    {
        ViewBag.Page = "CookiePolicy";
        ViewBag.SeoTitle = "Cookie, consenso e privacy – Asso Aste";
        ViewBag.SeoDescription = "Scopri come Asso Aste utilizza i cookie, gestisce il consenso degli utenti e personalizza contenuti e analisi del traffico.";
        ViewBag.SeoKeyWords = "";
        return View();
    }

    [Route("privacy-policy")]
    public IActionResult PrivacyPolicy()
    {
        ViewBag.Page = "PrivacyPolicy";
        ViewBag.SeoTitle = "Privacy Policy Asso Aste – Come trattiamo i tuoi dati";
        ViewBag.SeoDescription = "Con Asso Aste i tuoi dati sono al sicuro: trasparenza, sicurezza e controllo completo, in conformità con GDPR e normativa vigente.";
        return View();
    }

    [Route("termini-e-condizioni")]
    [Route("TerminiCondizioni")]
    public IActionResult TerminiCondizioni()
    {
        ViewBag.Page = "TerminiCondizioni";
        ViewBag.SeoTitle = "Termini e Condizioni di Servizio – Asso Aste";
        ViewBag.SeoDescription = "Leggi i termini e le condizioni di servizio di Asso Aste per l'utilizzo della piattaforma e dei servizi offerti.";
        return View();
    }

    [Route("modulo-tipo-di-recesso")]
    public IActionResult ModuloTipoDiRecesso()
    {
        ViewBag.Page = "ModuloTipoDiRecesso";
        ViewBag.SeoTitle = "Modulo tipo di recesso – Asso Aste";
        ViewBag.SeoDescription = "Consulta e scarica il modulo tipo di recesso dal contratto con Asso Aste, disponibile in PDF e Word.";
        return View();
    }
}
