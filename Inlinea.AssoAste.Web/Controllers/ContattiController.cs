using Inlinea.AssoAste.Helpers;
using Inlinea.AssoAste.Models;
using Inlinea.AssoAste.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace Inlinea.AssoAste.Controllers;

/// <summary>
/// Form Contatti: come il legacy crea contatto + richiesta e avvisa lo staff, ma tramite il nuovo Backend.
/// Differenze volute: un contatto già esistente non viene sovrascritto da un form anonimo; l'email allo staff
/// usa il modello "contatti-staff" (mittente del sito, "Rispondi a" il visitatore) invece di falsificare il mittente.
/// </summary>
public class ContattiController(IBackendSito backend, IRecaptcha recaptcha, ILogger<ContattiController> log) : Controller
{
    static readonly Dictionary<string, string> TipoUtenteLabels = new() { ["1"] = "Professionista", ["2"] = "Gestore di asset immobiliari", ["3"] = "Privato" };
    static readonly Dictionary<string, string> RuoloLabels = new() { ["1"] = "Venditore", ["2"] = "Acquirente" };
    // Valori concordati con l'agenzia per la configurazione GTM (evento form_submit_success)
    static readonly Dictionary<string, string> GtmTipoUtente = new() { ["1"] = "professionista", ["2"] = "gestore_asset", ["3"] = "privato" };
    static readonly Dictionary<string, string> GtmRuolo = new() { ["1"] = "venditore", ["2"] = "acquirente" };

    static string Etichetta(Dictionary<string, string> mappa, string? valore) => mappa.TryGetValue(valore ?? "", out var e) ? e : valore ?? "";

    void Seo()
    {
        ViewBag.Page = "Contatti";
        ViewBag.SeoTitle = "Contatta Asso Aste – Consulenza e assistenza";
        ViewBag.SeoDescription = "Compila il form per entrare in contatto con Asso Aste e ricevere supporto iniziale e informazioni personalizzate sulle tue esigenze.";
        ViewBag.SeoKeyWords = "";
    }

    [Route("contatti")]
    public IActionResult Index()
    {
        Seo();
        return View();
    }

    // Antiforgery verificato qui e non con il filtro: un token scaduto (es. pagina ripristinata dal browser) riporta al form
    // con i dati compilati invece di un 400 che diventerebbe la pagina d'errore.
    [HttpPost, Route("contatti/send"), IgnoreAntiforgeryToken]
    public async Task<IActionResult> Send(Contatto datiUtente, [FromServices] IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext))
        {
            Seo();
            ViewBag.RecaptchaError = "La sessione è scaduta: verifica i dati e invia di nuovo il modulo."; // la vista mostra questo avviso sopra il form
            return View("Index", datiUtente);
        }
        if (!datiUtente.privacy || !ModelState.IsValid)
        {
            Seo();
            return View("Index", datiUtente);
        }
        if (RecaptchaHelper.IsActionEnabled("contatti")
            && !await recaptcha.Valido(Request.Form["g-recaptcha-response"], "contatti", HttpContext.Connection.RemoteIpAddress?.ToString(), ct))
        {
            Seo();
            ViewBag.RecaptchaError = "Verifica anti-spam non superata. Riprova.";
            return View("Index", datiUtente);
        }

        Guid? incidentId = null;
        try
        {
            var contattoId = await backend.CercaContattoPerEmail(datiUtente.email, ct)
                ?? await backend.CreaContatto(new NuovoContatto(datiUtente.nome, datiUtente.cognome, datiUtente.email, datiUtente.telefono), ct);
            var descrizione = string.Join(Environment.NewLine,
                $"Tipo utente: {Etichetta(TipoUtenteLabels, datiUtente.tipoUtente)}",
                $"Ruolo: {Etichetta(RuoloLabels, datiUtente.ruolo)}",
                $"Messaggio: {datiUtente.messaggio}");
            incidentId = await backend.CreaRichiesta(new NuovaRichiesta(contattoId, "Richiesta informazioni", descrizione, 3, 100001), ct);
        }
        catch (BackendSitoException e)
        {
            log.LogError("Contatti: contatto/richiesta non creati: {Motivo}", e.Message);
        }

        var emailOk = false;
        try
        {
            await backend.InviaEmail("contatti-staff", new Dictionary<string, string?>
            {
                ["Utente.Email"] = datiUtente.email,
                ["Utente.Nome"] = datiUtente.nome,
                ["Utente.Cognome"] = datiUtente.cognome,
                ["Utente.Messaggio"] = datiUtente.messaggio,
                ["Utente.TipoUtente"] = Etichetta(TipoUtenteLabels, datiUtente.tipoUtente),
                ["Utente.ConsensoPrivacy"] = "Si",
            }, incidentId, ct);
            emailOk = true;
        }
        catch (BackendSitoException e)
        {
            log.LogError("Contatti: email allo staff non inviata: {Motivo}", e.Message);
        }

        if (incidentId is not null || emailOk)
        {
            // Evento GTM letto da /contatti/conferma: TempData garantisce un solo push per invio (non al refresh)
            TempData["GtmFormType"] = "contatti";
            TempData["GtmTipoUtente"] = GtmTipoUtente.GetValueOrDefault(datiUtente.tipoUtente ?? "");
            TempData["GtmRuolo"] = GtmRuolo.GetValueOrDefault(datiUtente.ruolo ?? "");
        }
        else TempData["Title"] = "Errore nell'invio dell'Email";

        return Redirect("/contatti/conferma");
    }

    [Route("contatti/conferma")]
    public IActionResult Conferma()
    {
        ViewBag.Title = TempData["Title"] ?? "Richiesta inviata con successo";
        return View();
    }
}
