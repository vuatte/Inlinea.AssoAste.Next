using Microsoft.AspNetCore.Mvc;

namespace Inlinea.AssoAste.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        ViewBag.Page = "home";
        ViewBag.SeoTitle = "Asso Aste consulenza e supporto specializzato alle aste immobiliari per privati, aziende e professionisti | Assoaste.it";
        ViewBag.SeoDescription = "Affidati ad Asso Aste: supporto tecnico, legale e fiscale per acquistare o vendere immobili con certezza e senza rischi.";
        ViewBag.SeoKeyWords = "";
        ViewBag.SeoImage = "https://www.assoaste.it/assets/images/home/og-image-home.jpg";
        return View();
    }
}
