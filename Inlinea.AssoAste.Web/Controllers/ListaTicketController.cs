using System.Globalization;
using System.Security.Claims;
using Inlinea.AssoAste.Code;
using Inlinea.AssoAste.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inlinea.AssoAste.Controllers;

/// <summary>
/// Area personale, servizi acquistati (fase 3b): le pratiche del cliente collegato, download del contratto e contabile del bonifico.
/// La proprietà della pratica la verifica il Backend (404 per le pratiche altrui). La firma apre DocuSign (embedded); la preistruttoria arriva dopo.
/// </summary>
[Authorize, IgnoreAntiforgeryToken]
public class ListaTicketController(IAccountSito account, IAntiforgery antiforgery, ILogger<ListaTicketController> log) : Controller
{
    const string Indisponibile = "Servizio momentaneamente non disponibile. Riprova tra qualche minuto.";

    int IdUtente() => int.Parse(User.FindFirstValue(SessioneSito.ClaimId)!, CultureInfo.InvariantCulture);

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.genericPage = "true";
        ViewBag.Title = "Servizi acquistati";
        ViewBag.Esito = TempData["Esito"];
        ViewBag.Errore = TempData["Errore"];
        try { return View(await account.Pratiche(IdUtente(), ct)); }
        catch (BackendSitoException e)
        {
            log.LogError("ListaTicket: lettura pratiche non riuscita: {Motivo}", e.Message);
            ViewBag.Errore = Indisponibile;
            return View(Array.Empty<PraticaSito>());
        }
    }

    [HttpGet]
    public async Task<IActionResult> DownloadContratto(Guid incidentId, CancellationToken ct)
    {
        FileScaricato? f;
        try { f = await account.ContrattoPratica(IdUtente(), incidentId, ct); }
        catch (BackendSitoException e)
        {
            log.LogError("ListaTicket: download contratto non riuscito: {Motivo}", e.Message);
            TempData["Errore"] = Indisponibile;
            return Redirect("/ListaTicket");
        }
        return f is null ? NotFound() : File(f.Contenuto, f.Mime, f.NomeFile);
    }

    /// <summary>Apre la firma DocuSign: l'URL arriva dal nostro Backend, quindi il redirect esterno è voluto (niente LocalRedirect).</summary>
    [HttpPost]
    public async Task<IActionResult> Firma(Guid incidentId, CancellationToken ct)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext))
            TempData["Errore"] = "La sessione è scaduta: ricarica la pagina e riprova.";
        else
        {
            try
            {
                if (await account.UrlFirma(IdUtente(), incidentId, ct) is { Length: > 0 } url) return Redirect(url);
                TempData["Errore"] = Indisponibile;
            }
            catch (AccountNonValidoException e) { TempData["Errore"] = e.Message; }
            catch (BackendSitoException e)
            {
                log.LogError("ListaTicket: avvio firma non riuscito: {Motivo}", e.Message);
                TempData["Errore"] = Indisponibile;
            }
        }
        return Redirect("/ListaTicket");
    }

    [HttpPost]
    public async Task<IActionResult> UploadContabile(Guid incidentId, IFormFile? file, CancellationToken ct)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext))
            TempData["Errore"] = "La sessione è scaduta: ricarica la pagina e riprova.";
        else if (file is null || file.Length == 0)
            TempData["Errore"] = "Nessun file selezionato.";
        else
        {
            try
            {
                await using var contenuto = file.OpenReadStream();
                await account.CaricaContabile(IdUtente(), incidentId, file.FileName, contenuto, ct);
                TempData["Esito"] = "Contabile caricata: la verificheremo a breve.";
            }
            catch (AccountNonValidoException e) { TempData["Errore"] = e.Message; }
            catch (BackendSitoException e)
            {
                log.LogError("ListaTicket: caricamento contabile non riuscito: {Motivo}", e.Message);
                TempData["Errore"] = Indisponibile;
            }
        }
        return Redirect("/ListaTicket");
    }
}
