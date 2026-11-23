using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Inlinea.AssoAste.Controllers;

/// <summary>
/// Pagine d'errore (rieseguite da UseStatusCodePagesWithReExecute / UseExceptionHandler) con il codice HTTP originale.
/// A differenza del legacy non mostrano mai messaggio e stack trace dell'eccezione.
/// </summary>
public class ErrorController : Controller
{
    [Route("Error/{codice:int}")]
    public IActionResult Stato(int codice)
    {
        Response.StatusCode = codice;
        // Riesecuzione: il canonical del layout userebbe /Error/{codice}; si usa l'URL che l'utente aveva chiesto
        var originale = HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath
            ?? HttpContext.Features.Get<IExceptionHandlerPathFeature>()?.Path;
        if (originale is not null) ViewBag.CanonicalUrl = "https://www.assoaste.it" + originale;
        return View(codice switch { 404 => "NotFound", 403 => "Forbidden", 429 => "TooManyRequests", _ => "InternalServerError" });
    }

    // URL del legacy (RouteConfig "Error404" e azioni con nome)
    [Route("Error/NotFound")] public IActionResult NotFound404() => Stato(404);
    [Route("Error/Forbidden")] public IActionResult Forbidden403() => Stato(403);
    [Route("Error/InternalServerError")] public IActionResult Errore500() => Stato(500);
}
