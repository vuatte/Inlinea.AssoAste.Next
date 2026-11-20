using Microsoft.AspNetCore.Mvc;

namespace Inlinea.AssoAste.Controllers;

/// <summary>Pagine statiche del sito (testi e SEO identici al PageController legacy). Preferenze e ricerca: fasi successive.</summary>
public class PageController : Controller
{
    [Route("contrattofirmato")]
    public IActionResult ContratoFirmato()
    {
        ViewBag.Page = "ContratoFirmato";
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
