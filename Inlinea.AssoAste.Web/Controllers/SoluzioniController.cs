using Inlinea.AssoAste.Models;
using Microsoft.AspNetCore.Mvc;

namespace Inlinea.AssoAste.Controllers;

/// <summary>
/// Pagine "Soluzioni" con le stesse route, ViewBag e modelli del SoluzioniController legacy.
/// shortcut: il carrello in Session (SelectedProducts, AddProduct/RemoveProduct) e i form che puntano a Ticket/Insert arrivano con la fase 4 (acquisto).
/// </summary>
public class SoluzioniController : Controller
{
    /// <summary>Modello dei form "richiedi informazioni" delle pagine soluzione (form verso Ticket/Insert, come nel legacy).</summary>
    static TicketModel Ticket(List<Product>? prodotti = null) => new()
    {
        Procedura = new Procedura(),
        Products = prodotti ?? [],
        controllerName = "Ticket",
        actionName = "Insert",
    };

    void Seo(string page, string? menu, string? titolo = null, string? descrizione = null, string? subMenu = null)
    {
        ViewBag.Soluzione = "Soluzione";
        ViewBag.Page = page;
        if (menu is not null) ViewBag.Menu = menu;
        if (subMenu is not null) ViewBag.SubMenu = subMenu;
        if (titolo is null) return;
        ViewBag.SeoTitle = titolo;
        ViewBag.SeoDescription = descrizione;
        ViewBag.SeoKeyWords = "";
    }

    [Route("supporto-tecnico-operativo-al-professionista")]
    public IActionResult SupportoTecnico()
    {
        Seo("SupportoTecnico", "PerChiVende", "Supporto tecnico operativo al professionista – Asso Aste",
            "Offriamo supporto tecnico-specialistico per procedure esecutive e concorsuali, affiancando curatori, professionisti delegati e incaricati nella gestione di attività complesse.");
        return View();
    }

    [Route("vendere-nel-privato")]
    public IActionResult VendereNelPrivato()
    {
        Seo("VendereNelPrivato", null, "Verifiche tecniche e legali per evitare sorprese e blocchi durante la trattativa di vendita di beni immobili e mobili – Asso Aste",
            "Progettato specificamente per i venditori privati, questo servizio ti offre una preparazione completa e dettagliata, assicurandoti che ogni aspetto della tua proprietà sia in regola e valorizzato al meglio fin dal primo momento.");
        return View();
    }

    [Route("prepara-la-vendita")]
    public IActionResult PreparaVendita()
    {
        Seo("PreparaVendita", "PerChiVende", "Prepara la vendita – Verifiche tecniche e legali Asso Aste",
            "Con una verifica completa e attenta di tutti gli aspetti della proprietà, il servizio assicura regolarità e  valorizzazione fin da subito.");
        return View(Ticket());
    }

    [Route("ottimizza-il-valore-fiscale")]
    public IActionResult OttimizzaValoreFiscale()
    {
        Seo("OttimizzaValoreFiscale", "PerChiVende", "Strategia fiscale e ottimizzazione imposte – Asso Aste",
            "Affidati ad Asso Aste per una gestione fiscale efficace: calcolo plusvalenze, esenzioni e piani su misura per vendite immobiliari e aziendali.");
        return View(Ticket());
    }

    [Route("ristruttura-il-debito-e-rilancia")]
    public IActionResult RistrutturaRiparti()
    {
        Seo("RistrutturaRiparti", "PerChiVende", "Crisi d’impresa e risanamento – Supporto specialistico Asso Aste",
            "Affiancamento tecnico, legale e operativo per professionisti che gestiscono crisi d’impresa: piani di risanamento sostenibili e rilancio sicuro.");
        return View(Ticket());
    }

    [Route("concludi-la-tua-vendita-privata")]
    public IActionResult ConcludiVenditaPrivata()
    {
        Seo("ConcludiVenditaPrivata", "PerChiVende", "Concludi la tua vendita privata in sicurezza – Asso Aste",
            "Assistenza legale e fiscale completa per vendite private: redazione contratti, negoziazione delle condizioni e supporto fino alla firma.");
        return View(Ticket());
    }

    [Route("pianifica-l-acquisto")]
    public IActionResult PianificaAcquisto()
    {
        Seo("PianificaAcquisto", "PerChiAcquista", "Pianifica il tuo acquisto affidandoti ad Asso Aste",
            "Definisci con Asso Aste il tuo percorso di acquisto: stime dei costi anche per acquisti all'asta, verifiche legali preliminari e supporto professionale.");
        // Prodotti a preventivo del legacy (id del catalogo CRM)
        return View(Ticket([
            new Product { Id = new Guid("6fcfb979-1042-f011-877a-7c1e5220dbd0"), Name = "Stima orientativa dei costi", isPreventivo = 1, Price = 0 },
            new Product { Id = new Guid("c3e4ec91-1042-f011-877a-7c1e5220dbd0"), Name = "Verifica legale preliminare", isPreventivo = 1, Price = 0 },
            new Product { Id = new Guid("653f2d23-f941-f011-877a-7c1e5277c7eb"), Name = "Valutazione Asta", isPreventivo = 1, Price = 0 },
        ]));
    }

    [Route("verifica-prima-di-acquistare")]
    public IActionResult VerificaPrima()
    {
        Seo("VerificaPrima", "PerChiAcquista", "Verifica e tutela il tuo acquisto – Asso Aste",
            "Evita sorprese: Asso Aste effettua verifiche legali, fiscali e tecniche complete per acquisti immobiliari e aziendali sicuri.");
        return View(Ticket());
    }

    [Route("investi-in-aziende-da-rilanciare")]
    public IActionResult AcquistaInvestiAziendeCrisi()
    {
        Seo("AcquistaInvestiAziendeCrisi", "PerChiAcquista", "Investi in aziende da rilanciare - Asso Aste al tuo fianco",
            "Acquisisci aziende in difficoltà con Asso Aste: due diligence, pianificazione strategica e supporto legale e fiscale per un rilancio sicuro.");
        return View(Ticket());
    }

    [Route("come-acquistare-in-asta-old")]
    public IActionResult HelpCenter()
    {
        Seo("HelpCenter", "PerChiAcquista", "Supporto per aste telematiche – Asso Aste",
            "La tua guida per partecipare a un’asta telematica senza errori: compilazione, firma digitale e deposito dell’offerta con Asso Aste.");
        return View(Ticket());
    }

    [Route("come-acquistare-in-asta")]
    public IActionResult HelpCenterV2(int? idAsta = null)
    {
        Seo("HelpCenterV2", "PerChiAcquista", "Trovare, comprendere, partecipare – Asso Aste",
            "Con noi individui l'immobile giusto, comprendi ogni dettaglio e presenti la tua offerta telematica correttamente.");
        ViewBag.IdAsta = idAsta;
        return View();
    }

    [Route("consulenza-specializzata")]
    public IActionResult ConsulenzaSpecializzata()
    {
        Seo("ConsulenzaSpecializzata", "PerChiAcquista", subMenu: "AcquistoInAstaGiudiziaria");
        return View(Ticket());
    }

    [Route("assistenza-offerta-telematica")]
    public IActionResult AssistenzaOffertaTelematica(int? idAsta)
    {
        Seo("AssistenzaOffertaTelematica", "PerChiAcquista", subMenu: "AcquistoInAstaGiudiziaria");
        // Prodotti di esempio del legacy (nomi "(sample)" del CRM di prova): mantenuti identici fino alla fase 4
        return View(Ticket([
            new Product { Id = new Guid("0926d4f5-aa43-ec11-8c60-000d3ab875e1"), Name = "SharePoint Online (sample)", isPreventivo = 1, Price = 0 },
            new Product { Id = new Guid("1126d4f5-aa43-ec11-8c60-000d3ab875e1"), Name = "Office Desktop for Small Business Premium (sample)", isPreventivo = 1, Price = 0 },
        ]));
    }
}
