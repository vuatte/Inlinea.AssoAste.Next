using System.Net;
using System.Text;

namespace Inlinea.AssoAste.Backend.Features.Email;

// Testi originali = quelli del legacy (sito e vecchia WebAPI, vedi docs/superpowers/notes-email-legacy.md),
// con i valori dinamici trasformati in segnaposto e saluto/chiusura dell'impaginazione portati nel testo.
public static partial class CatalogoEmail
{
    const string NoReply = "noreply@assoaste.it";
    const string SalutoSito = "<p>Caro Cliente,</p>";
    const string Chiusura = "<p>Cordiali saluti,<br><strong>Il Team Asso Aste</strong></p>";

    static CampoEmail T(string k, string e, string es, bool o = false) => new(k, e, TipoCampo.Testo, es, o);
    static CampoEmail L(string k, string e, bool o = true) => new(k, e, TipoCampo.Link, $"https://www.assoaste.it/esempio/{k.ToLowerInvariant()}", o);
    static CampoEmail I(string k, string e, string es, bool o = true) => new(k, e, TipoCampo.Indirizzo, es, o);

    static string H(string? s) => WebUtility.HtmlEncode(s ?? "");
    static string V(ContestoEmail c, string k) => c.Valori.TryGetValue(k, out var v) ? v ?? "" : "";

    static CampoEmail Elenco(string k, string e, params string[] esempi) => new(k, e, TipoCampo.Blocco, "", false,
        c => c.Elenchi.TryGetValue(k, out var l) && l.Count > 0 ? $"<ul>{string.Concat(l.Select(r => $"<li>{H(r.Testo)}</li>"))}</ul>" : "",
        esempi.Select(x => new RigaElenco(x)).ToList());

    static CampoEmail ClienteNome => T("Cliente.Nome", "Nome cliente", "Mario");
    static CampoEmail ClienteCognome => T("Cliente.Cognome", "Cognome cliente", "Rossi");
    static CampoEmail Ticket => T("Richiesta.Ticket", "Numero pratica", "CAS-02066-A1B2C3");

    static TestoEmail Testo(string mittenteNome, string a, string oggetto, string corpo, bool sito,
        string mittente = NoReply, string? rispondiA = null, bool unaPerDestinatario = false, bool? ccnGenerale = null) =>
        new(mittente, mittenteNome, rispondiA, a, null, null, ccnGenerale ?? sito, unaPerDestinatario, oggetto, corpo);

    static IEnumerable<DefinizioneEmail> ModelliSito()
    {
        CampoEmail utenteEmail = I("Utente.Email", "Email utente", "mario.rossi@example.com");
        CampoEmail utenteNome = T("Utente.Nome", "Nome utente", "Mario"), utenteCognome = T("Utente.Cognome", "Cognome utente", "Rossi");
        CampoEmail privacy = T("Utente.ConsensoPrivacy", "Consenso privacy (Si/No)", "Si");

        yield return new("account-attivazione", "Attivazione account",
            "Quando parte: un utente si registra sul sito. Contiene il link per attivare l'account.",
            AreaEmail.Sito, Impaginazione.Cliente,
            [utenteEmail, L("Link.Attivazione", "Link di attivazione")],
            Testo("Supporto AssoAste", "{{Utente.Email}}", "Attiva il tuo account AssoAste",
                SalutoSito + "<p>Grazie per esserti registrato su AssoAste!</p><p>Per attivare il tuo account, clicca sul seguente link:</p>" +
                "<p><a href=\"{{Link.Attivazione}}\">Attiva account</a></p>" + Chiusura, sito: true, ccnGenerale: false));

        yield return new("password-reset", "Reimpostazione password",
            "Quando parte: un utente chiede di reimpostare la password dal sito.",
            AreaEmail.Sito, Impaginazione.Cliente,
            [utenteEmail, L("Link.Reset", "Link di reimpostazione")],
            Testo("Supporto AssoAste", "{{Utente.Email}}", "Reset della password",
                SalutoSito + "<p>Per reimpostare la tua password, clicca sul seguente link:</p><p><a href=\"{{Link.Reset}}\">Reset Password</a></p>" + Chiusura,
                sito: true, ccnGenerale: false));

        yield return new("accesso-magic-link", "Link di accesso",
            "Quando parte: un utente chiede di accedere al sito con un link via email.",
            AreaEmail.Sito, Impaginazione.Cliente,
            [utenteEmail, L("Link.Accesso", "Link di accesso")],
            Testo("Supporto AssoAste", "{{Utente.Email}}", "Il tuo link di accesso ad AssoAste",
                SalutoSito + "<p>Per accedere ad AssoAste, clicca sul seguente link (valido 15 minuti):</p>" +
                "<p><a href=\"{{Link.Accesso}}\">Accedi ad AssoAste</a></p>" +
                "<p>Se non hai richiesto tu l'accesso, ignora questa email.</p>" + Chiusura, sito: true, ccnGenerale: false));

        yield return new("account-gia-registrato", "Account già registrato",
            "Quando parte: qualcuno tenta di registrarsi con un indirizzo che ha già un account. Contiene il link per accedere.",
            AreaEmail.Sito, Impaginazione.Cliente,
            [utenteEmail, L("Link.Accesso", "Link di accesso")],
            Testo("Supporto AssoAste", "{{Utente.Email}}", "Hai già un account AssoAste",
                SalutoSito + "<p>Questo indirizzo email risulta già registrato su AssoAste.</p>" +
                "<p>Per accedere, clicca sul seguente link (valido 15 minuti):</p><p><a href=\"{{Link.Accesso}}\">Accedi ad AssoAste</a></p>" +
                "<p>Se non sei stato tu, ignora questa email.</p>" + Chiusura, sito: true, ccnGenerale: false));

        yield return new("contatti-staff", "Messaggio dal form Contatti",
            "Quando parte: un visitatore invia il form Contatti del sito. Va allo staff; \"Rispondi a\" è l'utente.",
            AreaEmail.Sito, Impaginazione.Cliente,
            [utenteEmail, utenteNome, utenteCognome, T("Utente.Messaggio", "Messaggio", "Vorrei informazioni sul servizio."),
             T("Utente.TipoUtente", "Tipo utente", "Privato"), privacy],
            Testo("{{Utente.Nome}} {{Utente.Cognome}}", "ticket@assoaste.it", "Ticket - AssoAste",
                SalutoSito + "<p>{{Utente.Messaggio}}</p><hr><p><strong>Dati utente</strong>:<br><strong>Tipo utente</strong>: {{Utente.TipoUtente}}<br>" +
                "<strong>Nominativo</strong>: {{Utente.Nome}} {{Utente.Cognome}}<br><strong>Email</strong>: {{Utente.Email}}<br>" +
                "Consenso dati personali: {{Utente.ConsensoPrivacy}}</p><p><small><em>Mail inviata tramite form 'Contatti' del sito Asso Aste</em></small></p>" + Chiusura,
                sito: true, rispondiA: "{{Utente.Email}}"));

        yield return new("affidaci-vendita-staff", "Richiesta \"Affidaci la tua vendita\"",
            "Quando parte: un visitatore invia il form \"Affidaci la tua vendita giudiziaria\". Va allo staff vendite.",
            AreaEmail.Sito, Impaginazione.Cliente,
            [utenteEmail, utenteNome, utenteCognome, T("Utente.Note", "Note", "Immobile a Livorno."), privacy,
             new("Blocco.Note", "Note (solo se presenti)", TipoCampo.Blocco, "", false,
                 c => V(c, "Utente.Note") is { Length: > 0 } n ? $"<br><strong>Note</strong>: {H(n)}" : "")],
            Testo("{{Utente.Nome}} {{Utente.Cognome}}", "vendite@assoaste.it", "Ticket - AssoAste",
                SalutoSito + "<p><strong>Dati utente</strong>:<br><strong>Nominativo</strong>: {{Utente.Nome}} {{Utente.Cognome}}<br>" +
                "<strong>Email</strong>: {{Utente.Email}}{{Blocco.Note}}<br>Consenso dati personali: {{Utente.ConsensoPrivacy}}</p>" +
                "<p><small><em>Mail inviata tramite form 'Affidaci La Tua Vendita Giudiziaria' del sito Asso Aste</em></small></p>" + Chiusura,
                sito: true, rispondiA: "{{Utente.Email}}"));

        yield return new("acquisto-conferma", "Conferma richiesta e firma contratto",
            "Quando parte: un cliente invia una richiesta di acquisto dal sito. Spiega firma DocuSign, pagamento e condizioni.",
            AreaEmail.Sito, Impaginazione.Cliente,
            [I("Cliente.Email", "Email cliente", "mario.rossi@example.com"), ClienteNome, ClienteCognome, Ticket],
            Testo("Contratto AssoAste", "{{Cliente.Email}}", "Firma contratto e attivazione servizio – Asso Aste", AcquistoConferma, sito: true));

        yield return new("acquisto-notifica-staff", "Nuova richiesta (notifica interna)",
            "Quando parte: un cliente acquista dal sito. Va ai referenti dei pacchetti acquistati (uno per gruppo di destinatari).",
            AreaEmail.Sito, Impaginazione.Interna,
            [I("Staff.Destinatari", "Destinatari staff", "staff@assoaste.it"), Ticket, ClienteNome, ClienteCognome,
             Elenco("Elenco.Pacchetti", "Pacchetti acquistati", "Analisi preliminare", "Valutazione costi"),
             L("Link.SchedaRichiesta", "Link alla scheda della richiesta", o: false)],
            Testo("Asso Aste", "{{Staff.Destinatari}}", "Nuova richiesta Asso Aste – {{Richiesta.Ticket}}",
                "<p>Notifica interna.</p><p>Nuova richiesta di assistenza sul sito Asso Aste</p><p>Codice: {{Richiesta.Ticket}}<br>" +
                "Cliente: {{Cliente.Nome}} {{Cliente.Cognome}}<br>Pacchetti acquistati:</p><p>{{Elenco.Pacchetti}}</p>" +
                "<p><a href=\"{{Link.SchedaRichiesta}}\">Apri la richiesta</a></p><p><strong>Asso Aste</strong></p>", sito: true));
    }

    static IEnumerable<DefinizioneEmail> ModelliRichieste()
    {
        yield return new("preistruttoria-autologin", "Attivazione servizio — documentazione richiesta",
            "Quando parte: dopo la firma, lo staff invia la mail di preistruttoria. Contiene il link di accesso al modulo.",
            AreaEmail.Richieste, Impaginazione.Cliente,
            [I("Cliente.Email", "Email cliente", "mario.rossi@example.com"), ClienteNome, ClienteCognome, Ticket,
             L("Link.Preistruttoria", "Link al modulo di preistruttoria")],
            Testo("Contratto AssoAste", "{{Cliente.Email}}", "Attivazione del servizio – Documentazione richiesta",
                "<p>Gentile utente,</p><p>la ringraziamo per averci contattato.</p>" +
                "<p>Per completare l’attivazione del servizio abbiamo bisogno di raccogliere alcune informazioni e documenti preliminari. " +
                "La invitiamo a compilare il modulo disponibile al seguente <a href=\"{{Link.Preistruttoria}}\" target=\"_blank\">link</a></p>" +
                "<p>Una volta ricevuta la documentazione, provvederemo ad analizzarla e le forniremo tutte le indicazioni operative per proseguire correttamente.</p>" +
                "<p>Per qualsiasi esigenza, non esiti a contattarci.</p>" + Chiusura, sito: false));

        yield return new("preistruttoria-consulente", "Pratica al consulente",
            "Quando parte: lo staff invia la pratica ai consulenti. Un'email separata per ogni destinatario, con la scheda Word allegata.",
            AreaEmail.Richieste, Impaginazione.Cliente,
            [I("Consulente.Email", "Email consulenti (separate da ;)", "consulente@example.com"), ClienteNome, ClienteCognome, Ticket,
             T("Richiesta.Tribunale", "Tribunale", "Tribunale di Livorno"), T("Richiesta.TipoProcedura", "Tipo procedura", "Esecuzione immobiliare"),
             T("Richiesta.Ruolo", "Ruolo (numero/anno)", "123/2025"), T("Richiesta.IdAsta", "ID asta", "A-98765"),
             Elenco("Elenco.Servizi", "Servizi richiesti", "Analisi preliminare", "Valutazione costi"),
             new("Blocco.RiferimentiPratica", "Riferimenti pratica (tabella)", TipoCampo.Blocco, "", false, RiferimentiPratica),
             L("Link.Allegati", "Link per scaricare gli allegati")],
            Testo("Contratto AssoAste", "{{Consulente.Email}}", "Asso Aste - Pratica {{Richiesta.Ticket}} - Cliente {{Cliente.Nome}} {{Cliente.Cognome}}",
                "<p>Buongiorno,</p><p>Si informa che l'utente <strong>{{Cliente.Nome}} {{Cliente.Cognome}}</strong> ha richiesto i seguenti servizi:</p>" +
                "<p>{{Elenco.Servizi}}</p><p><strong>Riferimenti</strong></p><p>{{Blocco.RiferimentiPratica}}</p>" +
                "<p>In allegato è disponibile la scheda Word con i dati della preistruttoria.</p>" +
                "<p>Al seguente link è possibile scaricare gli allegati caricati dal cliente:</p>" +
                "<p><a href=\"{{Link.Allegati}}\" target=\"_blank\" style=\"display:inline-block; background-color:#0a7b9d; color:#ffffff; padding:12px 24px; text-decoration:none; border-radius:4px; font-weight:bold;\">Scarica allegati</a></p>" +
                Chiusura, sito: false, unaPerDestinatario: true));

        yield return new("richiesta-notifica-staff", "Notifica allo staff dalla richiesta (notifica interna)",
            "Quando parte: un operatore preme «Notifica allo staff» nella richiesta e sceglie i destinatari.",
            AreaEmail.Richieste, Impaginazione.Interna,
            [I("Staff.Destinatari", "Destinatari staff (separati da ;)", "staff@example.com"), Ticket, ClienteNome, ClienteCognome,
             Elenco("Elenco.Pacchetti", "Pacchetti acquistati", "Pacchetto A", "Pacchetto B"),
             L("Link.SchedaRichiesta", "Link alla scheda della richiesta", false), T("Operatore.Nome", "Operatore", "Mario Bianchi")],
            Testo("Asso Aste", "{{Staff.Destinatari}}", "Pratica {{Richiesta.Ticket}} – notifica dallo staff",
                "<p>Notifica interna.</p><p>Pratica {{Richiesta.Ticket}} – cliente {{Cliente.Nome}} {{Cliente.Cognome}}</p><p>{{Elenco.Pacchetti}}</p>" +
                "<p><a href=\"{{Link.SchedaRichiesta}}\">Apri la richiesta</a></p><p>{{Operatore.Nome}}</p>", sito: false));
    }

    static IEnumerable<DefinizioneEmail> ModelliFirma()
    {
        CampoEmail clienteEmail = I("Cliente.Email", "Email cliente", "mario.rossi@example.com");

        yield return new("firma-digitale-riconoscimento", "Riconoscimento firma digitale",
            "Quando parte: lo staff invia il link di riconoscimento per la firma digitale.",
            AreaEmail.Firma, Impaginazione.Cliente,
            [I("Destinatario.Email", "Email destinatario", "mario.rossi@example.com"), L("Link.Riconoscimento", "Link di riconoscimento")],
            Testo("Contratto AssoAste", "{{Destinatario.Email}}", "Riconoscimento Firma Digitale",
                "<p>Per il riconoscimento della firma digitale utilizzare il seguente <a href=\"{{Link.Riconoscimento}}\">link</a>.</p>" + Chiusura, sito: false));

        foreach (var (codice, nome, titolo) in new[]
        {
            ("firma-spid-3anni", "Voucher SPID/CIE 3 anni", "Dispositivo Firma Remota - Riconoscimento SPID/CIE (validità 3 anni)"),
            ("firma-spid-1ora", "Voucher SPID/CIE disposable 1 ora", "Dispositivo firma remota disposable - Riconoscimento SPID/CIE (1 Ora)"),
            ("firma-spid-1mese", "Voucher SPID/CIE long-lived 1 mese", "Dispositivo disposable long-lived - Riconoscimento SPID/CIE (1 Mese)"),
        })
        {
            var intestazione = titolo[..titolo.LastIndexOf(" (", StringComparison.Ordinal)];
            yield return new(codice, nome,
                "Quando parte: lo staff richiede un voucher Namirial di firma remota con riconoscimento SPID/CIE.",
                AreaEmail.Firma, Impaginazione.Cliente,
                [T("Voucher.Codice", "Codice voucher", "ABC123XYZ", o: true), L("Link.Voucher", "Link del voucher")],
                Testo("AssoAste", "staff@assoaste.it", titolo,
                    $"<p>{intestazione}</p><p>Voucher: <a href=\"{{{{Link.Voucher}}}}\">{{{{Voucher.Codice}}}}</a></p>" + Chiusura, sito: false));
        }

        yield return new("videoriconoscimento", "Videoriconoscimento Namirial",
            "Quando parte: lo staff invita il cliente al videoriconoscimento per la firma OTP.",
            AreaEmail.Firma, Impaginazione.Cliente,
            [clienteEmail, ClienteNome, ClienteCognome, L("Link.Videoriconoscimento", "Link al videoriconoscimento")],
            Testo("Contratto AssoAste", "{{Cliente.Email}}", "Videoriconoscimento tramite AssoAste", Videoriconoscimento, sito: false));

        yield return new("docusign-busta", "Email della busta DocuSign",
            "Quando parte: lo staff invia il contratto alla firma. Il testo lo spedisce DocuSign (solo testo semplice, senza impaginazione). Usata solo se il canale dell'email di firma (Configurazione › Impostazioni) è DocuSign.",
            AreaEmail.Firma, Impaginazione.Nessuna,
            [clienteEmail, ClienteNome, ClienteCognome, T("Richiesta.Ticket", "Numero pratica", "CAS-02066-A1B2C3", o: true),
             T("Documento.Nome", "Nome documento", "Modulo Ordine CAS-02066-A1B2C3")],
            Testo("AssoAste", "{{Cliente.Email}}", "Modulo Ordine {{Richiesta.Ticket}}",
                "<p>Gentile {{Cliente.Nome}} {{Cliente.Cognome}},</p><p>La invitiamo a firmare il documento relativo al Modulo Ordine {{Richiesta.Ticket}}.</p>",
                sito: false));

        yield return new("contratto-firma-assoaste", "Invito alla firma del contratto (da AssoAste)",
            "Quando parte: lo staff invia il contratto alla firma e il canale scelto nelle impostazioni è AssoAste (o rimanda l'email di firma). Porta il cliente direttamente alla firma (link valido finché il contratto è in attesa di firma). Usata solo se il canale dell'email di firma (Configurazione › Impostazioni) è AssoAste.",
            AreaEmail.Firma, Impaginazione.Cliente,
            [clienteEmail, ClienteNome, ClienteCognome, T("Richiesta.Ticket", "Numero pratica", "CAS-02066-A1B2C3", o: true),
             L("Link.Firma", "Link per firmare il contratto"), L("Link.AreaRiservata", "Link all'area riservata")],
            Testo("AssoAste", "{{Cliente.Email}}", "Modulo Ordine {{Richiesta.Ticket}} – firma del contratto",
                "<p>Gentile {{Cliente.Nome}} {{Cliente.Cognome}},</p>" +
                "<p>il Modulo Ordine {{Richiesta.Ticket}} è pronto per la firma.</p>" +
                "<p><a href=\"{{Link.Firma}}\" target=\"_blank\" style=\"display:inline-block; background-color:#0a7b9d; color:#ffffff; padding:12px 24px; text-decoration:none; border-radius:4px; font-weight:bold;\">Firma il contratto</a></p>" +
                "<p>Se ha scelto il pagamento con carta, lo completerà durante la firma.</p>" +
                "<p>In alternativa può firmarlo dalla sua <a href=\"{{Link.AreaRiservata}}\" target=\"_blank\">area riservata</a>.</p>" + Chiusura,
                sito: false));

        yield return new("pagamento-link", "Link per il pagamento",
            "Quando parte: il cliente firma il contratto con pagamento \"Carta con link\" (in automatico) o lo staff usa \"Invia link di pagamento\". Porta il cliente alla pagina di pagamento con carta (Stripe).",
            AreaEmail.Firma, Impaginazione.Cliente,
            [clienteEmail, ClienteNome, ClienteCognome, T("Richiesta.Ticket", "Numero pratica", "CAS-02066-A1B2C3", o: true),
             L("Link.Pagamento", "Link di pagamento")],
            Testo("AssoAste", "{{Cliente.Email}}", "Modulo Ordine {{Richiesta.Ticket}} – pagamento",
                "<p>Gentile {{Cliente.Nome}} {{Cliente.Cognome}},</p>" +
                "<p>il Modulo Ordine {{Richiesta.Ticket}} è firmato: per attivare il servizio completi il pagamento con carta.</p>" +
                "<p><a href=\"{{Link.Pagamento}}\" target=\"_blank\" style=\"display:inline-block; background-color:#0a7b9d; color:#ffffff; padding:12px 24px; text-decoration:none; border-radius:4px; font-weight:bold;\">Paga ora</a></p>" +
                "<p>Il link resta valido finché il pagamento non è completato.</p>" + Chiusura,
                sito: false));

        yield return new("contratto-avviso-staff", "Avviso allo staff sul contratto (notifica interna)",
            "Quando parte: il cliente firma o rifiuta il contratto. Va ai destinatari staff configurati sui pacchetti della richiesta.",
            AreaEmail.Firma, Impaginazione.Interna,
            [I("Staff.Destinatari", "Destinatari staff", "staff@assoaste.it"), T("Richiesta.Ticket", "Numero pratica", "CAS-02066-A1B2C3", o: true),
             T("Avviso.Testo", "Cosa è successo", "Il cliente ha firmato il contratto.", o: true),
             L("Link.SchedaRichiesta", "Link alla scheda della richiesta", o: false)],
            Testo("Asso Aste", "{{Staff.Destinatari}}", "Contratto – pratica {{Richiesta.Ticket}}",
                "<p>Notifica interna.</p><p>Pratica {{Richiesta.Ticket}}: {{Avviso.Testo}}</p>" +
                "<p><a href=\"{{Link.SchedaRichiesta}}\">Apri la richiesta</a></p><p><strong>Asso Aste</strong></p>", sito: false));

        yield return new("contabile-respinta", "Contabile del bonifico respinta",
            "Quando parte: lo staff respinge la contabile del bonifico caricata dal cliente. Riporta il motivo scritto dallo staff.",
            AreaEmail.Firma, Impaginazione.Cliente,
            [clienteEmail, ClienteNome, ClienteCognome, T("Richiesta.Ticket", "Numero pratica", "CAS-02066-A1B2C3", o: true),
             T("Contabile.Motivo", "Motivo del rifiuto", "L'importo del bonifico non corrisponde al totale del contratto.", o: true)],
            Testo("AssoAste", "{{Cliente.Email}}", "Pratica {{Richiesta.Ticket}} – contabile del bonifico non accettata",
                "<p>Gentile {{Cliente.Nome}} {{Cliente.Cognome}},</p>" +
                "<p>non abbiamo potuto accettare la contabile del bonifico caricata per la pratica {{Richiesta.Ticket}}, per questo motivo:</p>" +
                "<p>{{Contabile.Motivo}}</p>" +
                "<p>La invitiamo a caricare una nuova contabile dalla sua area riservata sul sito.</p>" + Chiusura,
                sito: false));
    }

    static string RiferimentiPratica(ContestoEmail c)
    {
        const string td = "<td style=\"padding:2px 12px 2px 0; font-weight:bold;\">";
        var sb = new StringBuilder("<table style=\"border-collapse:collapse; margin-bottom:12px;\">");
        void Riga(string etichetta, string valore) => sb.Append($"<tr>{td}{etichetta}:</td><td>{H(valore)}</td></tr>");
        Riga("Pratica", V(c, "Richiesta.Ticket") is { Length: > 0 } t ? t : "N/D");
        foreach (var (k, e) in new[] { ("Richiesta.Tribunale", "Tribunale"), ("Richiesta.TipoProcedura", "Tipo Procedura"), ("Richiesta.Ruolo", "Ruolo"), ("Richiesta.IdAsta", "ID Asta") })
            if (V(c, k) is { Length: > 0 } v) Riga(e, v);
        return sb.Append("</table>").ToString();
    }

    const string AcquistoConferma =
        "<p>Gentile Cliente,</p><p>abbiamo ricevuto correttamente la sua richiesta!</p>" +
        "<p>Un membro del Team Asso Aste la contatterà a breve per fornire tutte le informazioni necessarie e accompagnarla nei prossimi passaggi.</p>" +
        "<p>Nel frattempo, desideriamo anticiparle la procedura di attivazione del servizio e le principali condizioni contrattuali.</p>" +
        "<p><strong>Come funziona l’attivazione del servizio?</strong></p><p>Per attivare il servizio sarà necessario completare due semplici passaggi:</p>" +
        "<ol><li><p><strong>Firma digitale del contratto:</strong> dopo essere stato contattato dal nostro team, riceverà un’e-mail da DocuSign contenente il contratto da sottoscrivere digitalmente.</p></li>" +
        "<li><p><strong>Pagamento del servizio:</strong> potrà effettuare il pagamento online in modo sicuro oppure scegliere di pagare tramite bonifico bancario.</p></li></ol>" +
        "<p><strong>Come firmare il contratto?</strong></p><p>Quando riceverà l’e-mail da DocuSign, le basterà:</p>" +
        "<ol><li><p>Aprire l’e-mail e cliccare su \"Firma il contratto\".</p></li><li><p>Una volta aperto il documento, cliccare sul pulsante \"Inizia\" in alto a sinistra.</p></li>" +
        "<li><p>Seguire le indicazioni fino a cliccare su \"Firma\" per sottoscrivere il contratto.</p></li><li><p>Cliccare infine su \"Termina\" per completare la procedura.</p></li></ol>" +
        "<p><strong>Condizioni e termini del servizio</strong></p><p>Le ricordiamo alcune importanti condizioni relative all'attivazione:</p>" +
        "<ul><li><p><strong>Attivazione del servizio:</strong> avverrà esclusivamente dopo il completamento della firma del contratto e del pagamento.</p></li>" +
        "<li><p><strong>Termini di pagamento:</strong> il pagamento dovrà essere effettuato entro 7 (sette) giorni lavorativi dalla firma del contratto.</p></li>" +
        "<li><p><strong>Mancato pagamento:</strong> trascorso tale termine senza che il pagamento sia stato effettuato, l'ordine sarà considerato automaticamente decaduto.</p></li></ul>" +
        "<p><strong>Monitorare la richiesta</strong></p>" +
        "<p>Potrà seguire lo stato della sua pratica direttamente dalla tua area riservata Asso Aste, accessibile dal sito <a href=\"https://www.assoaste.it\">www.assoaste.it</a>, effettuando la registrazione o accedendo con le sue credenziali.</p>" +
        "<p>Per il momento non deve fare nulla: sarà il nostro team a contattarla e guidarla nei prossimi passaggi.</p>" +
        "<p>Grazie per aver scelto Asso Aste!</p>" + Chiusura;

    const string Videoriconoscimento =
        "<p>Gentile Utente,</p><p>La invitiamo a completare la procedura di videoriconoscimento tramite webcam con un operatore autorizzato Namirial S.p.A..</p>" +
        "<p>Per effettuare il videoriconoscimento dovrà cliccare sul link che trova sul fondo di questa email.</p>" +
        "<p>Sarà necessario essere in possesso del documento di identità inserito in fase di richiesta della firma OTP, del tesserino del codice fiscale, del cellulare con numero inserito in fase di richiesta dei servizi da lei acquistati, di una penna e di un foglio bianco. Sarà inoltre necessario essere davanti ad un pc dotato di webcam, cuffie con microfono o casse e microfono oppure utilizzare un cellulare o un tablet con videocamera frontale.</p>" +
        "<p>Di seguito l’elenco dei browser supportati:</p>" +
        "<p>Chrome per sistemi operativi Windows, Android e MAC - minima versione richiesta 75</p>" +
        "<p>Safari per sistemi operativi Apple (iOS, MacOS, iPadOS) - minima versione richiesta 14</p>" +
        "<p>Firefox per sistemi operativi Windows: minima versione richiesta 68</p>" +
        "<p>Opera per sistemi operativi Windows: minima versione richiesta 66</p>" +
        "<p>Edge per sistemi operativi Windows: minima versione richiesta 79</p>" +
        "<p>La informiamo che è possibile effettuare il videoriconoscimento esclusivamente dal lunedì al venerdì dalle ore 9.30 alle ore 12.30 e dalle ore 14 alle ore 18.</p>" +
        "<p><a href=\"{{Link.Videoriconoscimento}}\" target=\"_blank\" style=\"background-color: #007cba; color: white; padding: 10px 20px; text-decoration: none; border-radius: 5px;\">Effettua il Videoriconoscimento</a></p>" +
        Chiusura;
}
