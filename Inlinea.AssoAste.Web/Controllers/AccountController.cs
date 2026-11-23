using System.Globalization;
using System.Security.Claims;
using Inlinea.AssoAste.Code;
using Inlinea.AssoAste.Helpers;
using Inlinea.AssoAste.Models;
using Inlinea.AssoAste.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Inlinea.AssoAste.Controllers;

/// <summary>
/// Area personale, account (fase 3a): stesse URL del legacy, logica nel Backend (/api/sito/account).
/// I link delle email mostrano un pulsante: il token si consuma solo con il POST (i filtri antispam aprono i link).
/// Antiforgery verificato a mano come in ContattiController: token scaduto -> form con avviso invece di un 400.
/// </summary>
[IgnoreAntiforgeryToken]
public class AccountController(IAccountSito account, IRecaptcha recaptcha, IAntiforgery antiforgery, ILogger<AccountController> log) : Controller
{
    public const string PoliticaLimite = "account";
    const string Indisponibile = "Servizio momentaneamente non disponibile. Riprova tra qualche minuto.";

    void Pagina(string titolo)
    {
        ViewBag.genericPage = "true";
        ViewBag.Title = titolo;
    }

    async Task<bool> Valido()
    {
        if (await antiforgery.IsRequestValidAsync(HttpContext)) return true;
        ModelState.AddModelError("", "La sessione è scaduta: verifica i dati e invia di nuovo il modulo.");
        return false;
    }

    async Task<bool> Umano(string azione, CancellationToken ct)
    {
        if (!RecaptchaHelper.IsActionEnabled(azione)
            || await recaptcha.Valido(Request.Form["g-recaptcha-response"], azione, HttpContext.Connection.RemoteIpAddress?.ToString(), ct)) return true;
        ModelState.AddModelError("", "Verifica anti-spam non superata. Riprova.");
        return false;
    }

    void Guasto(BackendSitoException e, string operazione)
    {
        log.LogError("Account: {Operazione} non riuscita: {Motivo}", operazione, e.Message);
        ModelState.AddModelError("", Indisponibile);
    }

    // Stesse regole di PasswordSito.Valida nel Backend, ripetute qui per rimostrare il form invece di "link non valido".
    // shortcut: i caratteri fuori cp1252 (emoji) li rifiuta solo il Backend; se serve, far restituire al client il messaggio del 400.
    static string? RegolaPassword(string? p) =>
        p is null || p.Length < 10 ? "La password deve avere almeno 10 caratteri."
        : p.Length > 100 ? "La password non può superare 100 caratteri."
        : !p.Any(char.IsLetter) || !p.Any(c => c is >= '0' and <= '9') ? "La password deve contenere almeno una lettera e un numero."
        : null;

    // I token nuovi sono base64url senza punti; quelli JWT del legacy (con i punti) non valgono più (taglio netto, spec 3a).
    static bool FormatoToken(string? t) => !string.IsNullOrWhiteSpace(t) && t.Length <= 200 && !t.Contains('.');

    ViewResult LinkNonValido()
    {
        Pagina("Link non valido");
        return View("LinkNonValido", new EmailModel());
    }

    int IdUtente() => int.Parse(User.FindFirstValue(SessioneSito.ClaimId)!, CultureInfo.InvariantCulture);

    /// <summary>Consuma il token; Backend giù -> null con errore nel ModelState (la vista resta), token rifiutato -> LinkNonValido.</summary>
    async Task<IActionResult?> Entra(string? token, string scopo, string? nuovaPassword, CancellationToken ct)
    {
        if (!FormatoToken(token)) return LinkNonValido();
        UtenteSito? u;
        try { u = await account.ConsumaToken(token!, scopo, nuovaPassword, ct); }
        catch (BackendSitoException e) { Guasto(e, "consumo token"); return null; }
        if (u is null) return LinkNonValido();
        await SessioneSito.Accedi(HttpContext, u);
        return Redirect("/Account/Profilo"); // shortcut: diventa "Servizi acquistati" con la fase 3b
    }

    // ---- Login con password ----

    [HttpGet]
    public IActionResult Login(string? token, string? returnUrl)
    {
        if (!string.IsNullOrEmpty(token)) return LinkNonValido(); // vecchi link di autologin del legacy
        Pagina("Login");
        return View(new LoginModel { ReturnUrl = returnUrl });
    }

    [HttpPost, EnableRateLimiting(PoliticaLimite)]
    public async Task<IActionResult> Login(LoginModel m, CancellationToken ct)
    {
        Pagina("Login");
        if (!await Valido() || !ModelState.IsValid) return View(m);
        UtenteSito? u;
        try { u = await account.Login(m.Email!, m.Password!, ct); }
        catch (BackendSitoException e) { Guasto(e, "login"); return View(m); }
        if (u is null)
        {
            ModelState.AddModelError("", "Email o password non corretti.");
            return View(m);
        }
        await SessioneSito.Accedi(HttpContext, u);
        return Redirect(Url.IsLocalUrl(m.ReturnUrl) ? m.ReturnUrl! : "/");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        if (await antiforgery.IsRequestValidAsync(HttpContext))
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/");
    }

    // ---- Magic link ----

    [HttpGet]
    public IActionResult MagicLink()
    {
        Pagina("Accedi con un link");
        return View(new EmailModel());
    }

    [HttpPost, EnableRateLimiting(PoliticaLimite)]
    public async Task<IActionResult> MagicLink(EmailModel m, CancellationToken ct)
    {
        Pagina("Accedi con un link");
        if (!await Valido() || !ModelState.IsValid || !await Umano("magic_link", ct)) return View(m);
        try { await account.RichiediMagicLink(m.Email!, ct); }
        catch (BackendSitoException e) { Guasto(e, "richiesta magic link"); return View(m); }
        return EmailInviata();
    }

    [HttpGet]
    public IActionResult Accedi(string? token)
    {
        if (!FormatoToken(token)) return LinkNonValido();
        Pagina("Accedi");
        return View(new TokenModel { Token = token });
    }

    [HttpPost]
    public async Task<IActionResult> Accedi(TokenModel m, CancellationToken ct)
    {
        Pagina("Accedi");
        if (!await Valido()) return View(m);
        return await Entra(m.Token, "MagicLink", null, ct) ?? View(m);
    }

    ViewResult EmailInviata()
    {
        Pagina("Controlla la tua email");
        return View("EmailInviata");
    }

    // ---- Registrazione e attivazione ----

    [HttpGet]
    public IActionResult Registrazione()
    {
        Pagina("Registrazione");
        return View(new RegistrazioneViewModel());
    }

    [HttpPost, EnableRateLimiting(PoliticaLimite)]
    public async Task<IActionResult> Registrazione(RegistrazioneViewModel m, CancellationToken ct)
    {
        Pagina("Registrazione");
        if (RegolaPassword(m.Password) is { } errore) ModelState.AddModelError(nameof(m.Password), errore);
        if (!await Valido() || !ModelState.IsValid || !await Umano("registrazione", ct)) return View(m);
        try
        {
            var tipi = await account.Consensi(ct);
            await account.Registra(new DatiRegistrazione(m.Nome!, m.Cognome!, m.Email!, m.Telefono, m.CodiceFiscale, m.Password!,
                ConsensiLegacy.Valori(tipi, m.ConsensoPrivacy, m.PrivacyNewsletter, m.PrivacySocietaGruppo, m.ConsensoTermini)), ct);
        }
        catch (AccountNonValidoException e) { ModelState.AddModelError("", e.Message); return View(m); }
        catch (BackendSitoException e) { Guasto(e, "registrazione"); return View(m); }
        return EmailInviata();
    }

    [HttpGet]
    public IActionResult ConfermaRegistrazione(string? token)
    {
        if (!FormatoToken(token)) return LinkNonValido();
        Pagina("Attiva il tuo account");
        return View("ActivateAccount", new TokenModel { Token = token });
    }

    [HttpGet]
    public IActionResult ActivateAccount(string? token) => ConfermaRegistrazione(token);

    [HttpPost, ActionName("ConfermaRegistrazione")]
    public async Task<IActionResult> Attiva(TokenModel m, CancellationToken ct)
    {
        Pagina("Attiva il tuo account");
        if (!await Valido()) return View("ActivateAccount", m);
        return await Entra(m.Token, "Attivazione", null, ct) ?? View("ActivateAccount", m);
    }

    // ---- Recupero password ----

    [HttpGet]
    public IActionResult RecoverPassword()
    {
        Pagina("Recupero password");
        return View(new EmailModel());
    }

    [HttpPost, EnableRateLimiting(PoliticaLimite)]
    public async Task<IActionResult> RecoverPassword(EmailModel m, CancellationToken ct)
    {
        Pagina("Recupero password");
        if (!await Valido() || !ModelState.IsValid || !await Umano("recupero_password", ct)) return View(m);
        try { await account.RichiediReset(m.Email!, ct); }
        catch (BackendSitoException e) { Guasto(e, "recupero password"); return View(m); }
        return EmailInviata();
    }

    [HttpGet]
    public IActionResult ResetPassword(string? token)
    {
        if (!FormatoToken(token)) return LinkNonValido();
        Pagina("Imposta nuova password");
        return View(new ResetPasswordModel { Token = token });
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordModel m, CancellationToken ct)
    {
        Pagina("Imposta nuova password");
        if (RegolaPassword(m.Password) is { } errore) ModelState.AddModelError(nameof(m.Password), errore);
        if (!await Valido() || !ModelState.IsValid) return View(m);
        return await Entra(m.Token, "Reset", m.Password, ct) ?? View(m);
    }

    // ---- Profilo ----

    [Authorize, HttpGet]
    public async Task<IActionResult> Profilo(CancellationToken ct)
    {
        Pagina("Profilo");
        ViewBag.SuccessMessage = TempData["Successo"];
        ProfiloSito? p;
        try { p = await account.Profilo(IdUtente(), ct); }
        catch (BackendSitoException e)
        {
            Guasto(e, "lettura profilo");
            return View("Profilo", new ProfiloViewModel { Email = User.FindFirstValue(ClaimTypes.Email) });
        }
        if (p is null)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Redirect("/Account/Login");
        }
        var (privacy, newsletter, gruppo, termini) = ConsensiLegacy.Caselle(p.Consensi);
        return View("Profilo", new ProfiloViewModel
        {
            Email = p.Email, Nome = p.Nome, Cognome = p.Cognome, CodiceFiscale = p.CodiceFiscale, Telefono = p.Telefono,
            Privacy = privacy, PrivacyNewsletter = newsletter, PrivacySocietaGruppo = gruppo, ConsensoTermini = termini,
        });
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Profilo(ProfiloViewModel m, CancellationToken ct)
    {
        Pagina("Profilo");
        m.Email = User.FindFirstValue(ClaimTypes.Email);
        if (!await Valido() || !ModelState.IsValid) return View(m);
        var id = IdUtente();
        try
        {
            var tipi = await account.Consensi(ct);
            await account.AggiornaProfilo(id, new DatiProfilo(m.Nome!, m.Cognome!, m.Telefono, m.CodiceFiscale,
                ConsensiLegacy.Valori(tipi, m.Privacy, m.PrivacyNewsletter, m.PrivacySocietaGruppo, m.ConsensoTermini)), ct);
        }
        catch (AccountNonValidoException e) { ModelState.AddModelError("", e.Message); return View(m); }
        catch (BackendSitoException e) { Guasto(e, "aggiornamento profilo"); return View(m); }
        // Nome nel cookie aggiornato; lo stamp non cambia
        await SessioneSito.Accedi(HttpContext, new UtenteSito(id, m.Nome, m.Cognome, m.Email ?? "", Guid.Parse(User.FindFirstValue(SessioneSito.ClaimStamp)!)));
        TempData["Successo"] = "Dati salvati.";
        return Redirect("/Account/Profilo");
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> CambiaPassword(CambioPasswordModel m, CancellationToken ct)
    {
        if (RegolaPassword(m.NuovaPassword) is { } errore) ModelState.AddModelError(nameof(m.NuovaPassword), errore);
        if (await Valido() && ModelState.IsValid)
        {
            var id = IdUtente();
            try
            {
                if (await account.CambiaPassword(id, m.PasswordAttuale!, m.NuovaPassword!, ct))
                {
                    // Il cambio password rinnova lo stamp: senza un cookie nuovo la sessione cadrebbe alla riconvalida.
                    try
                    {
                        if (await account.Profilo(id, ct) is { } p)
                            await SessioneSito.Accedi(HttpContext, new UtenteSito(p.Id, p.Nome, p.Cognome, p.Email, p.Stamp));
                    }
                    catch (BackendSitoException e) { log.LogWarning("Account: cookie non rinnovato dopo il cambio password: {Motivo}", e.Message); }
                    TempData["Successo"] = "Password aggiornata.";
                    return Redirect("/Account/Profilo");
                }
                ModelState.AddModelError("", "La password attuale non è corretta.");
            }
            catch (BackendSitoException e) { Guasto(e, "cambio password"); }
        }
        return await Profilo(ct);
    }
}
