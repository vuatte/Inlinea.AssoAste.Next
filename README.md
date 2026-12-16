# AssoAste Next: come avviare Backend e Client in locale

Back-office AssoAste fuori dal CRM: **Backend** ASP.NET Core .NET 10 (`Inlinea.AssoAste.Backend`) e **Client** React + TanStack + shadcn/ui (`Inlinea.AssoAste.Client`).

Configurazione e pubblicazione sui server: vedi [DEPLOY.md](DEPLOY.md).

| Cosa | Indirizzo locale |
|---|---|
| Backend HTTPS | https://localhost:7064 |
| Backend HTTP | http://localhost:5187 |
| Client (Vite) | http://localhost:5173 |
| Controllo vita | https://localhost:7064/health → `{"status":"ok"}` |
| OpenAPI (solo Development) | https://localhost:7064/openapi/v1.json |

---

## 1. Prerequisiti (una volta per PC)

| Strumento | Versione | Verifica |
|---|---|---|
| .NET SDK | 10.x | `dotnet --version` |
| Node.js | 24.x | `node --version` |
| pnpm | 12.x | `pnpm --version` (se manca: `corepack enable`) |
| dotnet-ef (solo per le migration) | consigliato 10.x | `dotnet ef --version` → aggiornare con `dotnet tool update -g dotnet-ef` |

Serve anche:
- un PC **nel dominio** (il login usa l'account Windows tramite Negotiate/Kerberos);
- accesso al SQL Server di sviluppo `DBSERVERAG-DEV`, database `ASSOASTE`.

Certificato HTTPS di sviluppo (una volta sola):

```powershell
dotnet dev-certs https --trust
```

---

## 2. Configurazione (una volta per PC)

### 2.1 Segreti del Backend (user-secrets)

I valori reali **non stanno mai nel repo**: stanno nei user-secrets del tuo profilo Windows. Per vedere cosa è già impostato:

```powershell
dotnet user-secrets list --project Inlinea.AssoAste.Backend
```

Chiavi necessarie:

| Chiave | A cosa serve | Come impostarla |
|---|---|---|
| `ConnectionStrings:AssoAste` | DB di sviluppo (quella in `appsettings.json` punta a `Server=.`, che non risponde) | `dotnet user-secrets set "ConnectionStrings:AssoAste" "Server=DBSERVERAG-DEV;Database=ASSOASTE;Integrated Security=true;TrustServerCertificate=true" --project Inlinea.AssoAste.Backend` |
| `Jwt:SigningKey` | firma dei token del Client; **diversa** da quella della vecchia WebAPI, almeno 32 caratteri casuali | `dotnet user-secrets set "Jwt:SigningKey" "<chiave casuale>" --project Inlinea.AssoAste.Backend` |
| `Auth:BootstrapAdmins:0` | il tuo account diventa Admin al primo accesso | `dotnet user-secrets set "Auth:BootstrapAdmins:0" "DOMINIO\utente" --project Inlinea.AssoAste.Backend` |
| `OpenCluster:BaseUrl`, `OpenCluster:User`, `OpenCluster:Password` | simulazione delle ricerche salvate | `.\Inlinea.AssoAste.Backend\scripts\imposta-segreti-opencluster.ps1` (li copia dal `Web.config` del repo legacy accanto, senza stamparli) |
| `DocuSign:AuthServer`, `DocuSign:IntegrationKey`, `DocuSign:UserId`, `DocuSign:AccountId`, `DocuSign:Scope`, `DocuSign:PrivateKey`, `DocuSign:StripeGatewayId` | firma del contratto con DocuSign (account demo, login JWT; per `DocuSign:HmacKey` e `DocuSign:UrlWebhook` vedi 7.1) | `.\Inlinea.AssoAste.Backend\scripts\imposta-segreti-docusign.ps1` (li legge dalle variabili `var_docusign_api_*` del CRM sandbox, senza stamparli; richiede prima i segreti `Crm:*`) |
| `Stripe:SecretKey` | pagamento con carta (link Stripe), chiave in modalità test (`sk_test_…` o `rk_test_…`) | vedi 7.2 |
| `Stripe:WebhookSecret` | firma dei webhook Stripe (`whsec_…`) | vedi 7.2 |
| `Stripe:UrlPagamento` | indirizzo pubblico di `/paga` sul Backend (es. `https://<backend>/paga`), usato per comporre il link | vedi 7.2 |
| `DocuSign:UrlFirma` | indirizzo pubblico di `/firma` sul Backend (es. `https://<backend>/firma`), per il pulsante dell'email di firma AssoAste; senza, il pulsante porta all'area riservata | vedi 7.1 |

Facoltative: `Allegati:Root` (cartella allegati, predefinita `App_Data/allegati` dentro il Backend) e `Auth:ServiceTokenAdmins:0` (chi può emettere i token di servizio del sito).

> Una chiave casuale si genera così in PowerShell: `[Convert]::ToBase64String((1..48 | % { Get-Random -Max 256 }) -as [byte[]])`

### 2.2 Database: migration

Il Backend usa gli schemi `crm` e `accessi` nello stesso DB `ASSOASTE`. Le migration vanno applicate **da un account con diritti di creazione** (non quello dell'applicazione):

```powershell
.\Inlinea.AssoAste.Backend\scripts\aggiorna-db.ps1                 # applica a DBSERVERAG-DEV / ASSOASTE
.\Inlinea.AssoAste.Backend\scripts\aggiorna-db.ps1 -SoloScript     # oppure: genera solo lo script SQL idempotente per un DBA
```

Lo script è idempotente: si può rilanciare dopo ogni nuova migration.

### 2.3 Client: indirizzo del Backend

Il Client legge `VITE_API_URL` da `Inlinea.AssoAste.Client\.env.local` (file ignorato da git). Deve contenere:

```
VITE_API_URL=https://localhost:7064
```

Poi installa le dipendenze:

```powershell
cd Inlinea.AssoAste.Client
pnpm install
```

---

## 3. Avvio

### Opzione A: VS Code (consigliata)

1. Apri la cartella `Inlinea.AssoAste.Next` in VS Code.
2. Pannello **Esegui e debug** (Ctrl+Shift+D) → scegli **"Backend + Client"** → F5.

Succede questo:
- compila il Backend (task `build-backend`) e lo avvia su https://localhost:7064 con debugger;
- avvia `pnpm dev` (task `client-dev`) e apre Chrome su http://localhost:5173 con debugger.

Fermando la sessione si fermano entrambi. Si possono avviare anche separatamente: "Backend (.NET)" o "Client (Chrome)".

### Opzione B: due terminali

Terminale 1, Backend:

```powershell
cd Inlinea.AssoAste.Backend
dotnet run --launch-profile https
```

Terminale 2, Client:

```powershell
cd Inlinea.AssoAste.Client
pnpm dev
```

Poi apri http://localhost:5173.

### Opzione C: Visual Studio

Apri `Inlinea.AssoAste.Next.slnx`, imposta come progetti di avvio multipli `Inlinea.AssoAste.Backend` (profilo `https`) e `Inlinea.AssoAste.Client`, poi F5.

---

## 4. Verifica che funzioni

1. https://localhost:7064/health risponde `{"status":"ok"}`.
2. Nel log del Backend **non** compare "Controllo Admin all'avvio non riuscito" (se compare: DB non raggiungibile o migration non applicate).
3. Su http://localhost:5173 il Client chiede un token a `POST /auth/token` con le tue credenziali Windows e ti porta alla prima pagina consentita.
4. Pagine da aprire (il router usa l'hash): elenco e scheda richieste, http://localhost:5173/#/clienti/utenti-ricerche, `#/accessi/utenti`, `#/accessi/ruoli`.

I log sono nella console e in `Inlinea.AssoAste.Backend\logs\assoaste-AAAAMMGG.log`.

---

## 5. Test e build

```powershell
dotnet test Inlinea.AssoAste.Backend.Tests -c Release   # usa Release se il Backend è avviato: Debug ha le DLL bloccate
cd Inlinea.AssoAste.Client
pnpm lint                                               # oxlint (regole dei hook React incluse)
pnpm test                                               # Vitest: api.ts (token, 401, impersonificazione), guardie, prodotti
pnpm test:e2e                                           # Playwright con Edge, SOLA LETTURA: richiede il Backend avviato e un utente con tutti i permessi
pnpm build                                              # tsc + vite; riscrive dist/ (tracciata da git)
```

---

## 6. Import dal CRM Dynamics

Il progetto `Inlinea.AssoAste.Import` copia **tutto** il CRM (prodotti, contatti e aziende, richieste, righe, preistruttorie, offerenti, note con documenti) nello schema `crm`. Legge il CRM **solo in lettura** e si può rilanciare quante volte serve: aggiorna ciò che c'è già (il CRM ha sempre ragione) e non crea duplicati.

**Una volta per PC** — credenziali dell'app Entra (le stesse della vecchia WebAPI) negli user-secrets, più l'host della sandbox:

```powershell
.\Inlinea.AssoAste.Backend\scripts\imposta-segreti-crm.ps1 -SandboxHost inlinea-sandbox.crm4.dynamics.com
```

**Uso** (sempre `-c Release` se il Backend è avviato):

```powershell
$all = "$PWD\Inlinea.AssoAste.Backend\App_Data\allegati"   # in sviluppo; in esercizio la stessa cartella allegati del sito
dotnet run --project Inlinea.AssoAste.Import -c Release -- --crm https://inlinea-sandbox.crm4.dynamics.com --prova --allegati $all   # controlla, non scrive
dotnet run --project Inlinea.AssoAste.Import -c Release -- --crm https://inlinea-sandbox.crm4.dynamics.com --allegati $all           # importa
```

- `--crm` è obbligatorio. Un host diverso dalla sandbox configurata va **riscritto a mano** per conferma: è la protezione contro la produzione. Si importa dalla produzione solo su decisione esplicita e verso un DB che non ha mai ricevuto dati della sandbox (l'import rifiuta di mescolare due organizzazioni).
- `--scopri` scarica solo i metadati dei campi in `scopri-<host>.txt` (ignorato da git).
- Il riepilogo finale elenca per entità letti / creati / aggiornati / scartati. Esce con codice 1 se ci sono scarti o avvisi. Nella sandbox gli scarti attesi sono record **orfani nel CRM** (righe, preistruttorie e offerenti senza richiesta) e le **seconde preistruttorie** di una stessa richiesta (si tiene quella indicata dalla richiesta).
- **Numerazione**: dopo l'import le nuove richieste devono ripartire dopo l'ultimo ticket CRM. Il login dell'applicazione di norma non può modificare la sequence: in quel caso il riepilogo stampa un `AVVISO` con il comando `ALTER SEQUENCE … RESTART WITH n` da far eseguire a un account con diritti (come per le migration).

---

## 7. Email e modelli email

Le email partono da un unico servizio del Backend (`Features/Email`). I testi stanno nel DB (`crm.ModelloEmail`) e lo staff li modifica da **Configurazione → Modelli email** (http://localhost:5173/#/configurazione/modelli-email, permesso `email.modelli.gestisci`, di default solo Admin). Serve la migration `ModelliEmail` (`aggiorna-db.ps1`); all'avvio il Backend crea i modelli mancanti con il testo originale del legacy, senza mai sovrascrivere quelli esistenti.

**Invio** (sezione `Email` della configurazione):

| Chiave | Uso |
|---|---|
| `Email:Smtp:CartellaPickup` | sviluppo: le email diventano file `.eml` in questa cartella (in `appsettings.Development.json`: `C:\Temp\assoaste-next`). Se impostata vince sull'SMTP |
| `Email:Smtp:Host`, `Porta` (25), `Utente`, `Password`, `Sicurezza` (`Auto`/`Nessuna`/`StartTls`/`SslOnConnect`) | produzione: server SMTP. Credenziali solo in user-secrets / config del server |
| `Email:Test:Attivo`, `Email:Test:A`, `Email:Test:IncludiReali` | dirottamento di test: tutte le email vanno a `Test:A` (Cc e Ccn tolti, salvo `IncludiReali`). **Se `Attivo` non è indicato è acceso fuori da Production**; acceso e `Test:A` vuoto = errore |
| `Email:CcnGenerale` | copia nascosta aggiunta ai modelli che la prevedono (quelli del sito, come il legacy). Solo in user-secrets / config |

Senza `CartellaPickup` né `Host` il Backend non parte. In sviluppo imposta l'indirizzo di test: `dotnet user-secrets set "Email:Test:A" "tuo.nome@inlinea.net" --project Inlinea.AssoAste.Backend`.

**Da fare una volta dopo il primo avvio:** caricare le condizioni generali di servizio (`AA-condizioni-generali-di-servizio.pdf`, nel repo legacy `Inlinea.AssoAste\Helpers\Templates`) come allegato del modello "Conferma richiesta e firma contratto".

**Per il sito** (quando verrà adeguato): `POST /api/email/invia` con token di servizio sulla risorsa `email`, corpo `{ codice, valori: { "Cliente.Email": "…" }, elenchi: { "Elenco.Pacchetti": [{ testo }] }, incidentId? }`. Il sito manda dati, mai HTML: elenchi e tabelle li impagina il Backend.

**Acquisto dal sito** (quando verrà adeguato): `POST /api/acquisto` con token di servizio sulla risorsa `acquisto` (da aggiungere ad `allowedControllers` del token del sito). Crea contatto (se l'email non esiste già: un contatto esistente non viene modificato), richiesta e righe in un solo salvataggio, aggiunge da sé il Bollo Digitale (prodotti con "Aggiunge il Bollo Digitale"), poi invia "Conferma richiesta" al cliente e "Nuova richiesta" allo staff. Risponde 201 `{ incidentId, ticket, contattoId }`, 400 `{ message }` per dati non validi. Configurazione:

| Chiave | Valore |
|---|---|
| `Acquisto:DestinatariStaff` | indirizzi della notifica interna, separati da `;` (vuoto = notifica non inviata, con avviso nel log) |
| `Acquisto:UrlBackOffice` | indirizzo del back-office, per il link alla scheda richiesta nella notifica (es. `https://backoffice.assoaste.it`) |

### 7.1 Firma del contratto con DocuSign

Il contratto si firma con una busta DocuSign (email al cliente, oppure pulsante "Firma contratto" in `/ListaTicket`). Le chiavi `DocuSign:*` si impostano come in 2.1. Servono in più due chiavi, che lo script non imposta:

1. **Chiave HMAC** (`DocuSign:HmacKey`): in DocuSign demo, Admin › Connect › Connect Keys › "Add Secret Key"; copia la chiave appena creata e salvala con questa riga unica (PowerShell 7; la chiave non compare né nella cronologia né a schermo, e stampa solo la lunghezza). Incollala da sola, prima del tasto Invio non incollare altro:

   ```powershell
   $k = (Read-Host 'Chiave HMAC' -MaskInput).Trim(); if ($k.Length -ge 32) { dotnet user-secrets set 'DocuSign:HmacKey' $k --project Inlinea.AssoAste.Backend | Out-Null; "Salvata ($($k.Length) caratteri)" } else { "Errore: chiave di $($k.Length) caratteri, ne servono almeno 32" }
   ```

   Nelle impostazioni Connect dell'account l'HMAC deve essere abilitato, altrimenti le notifiche arrivano senza firma e il Backend le rifiuta (401).
2. **Webhook** (`DocuSign:UrlWebhook`): DocuSign deve raggiungere il Backend da internet, quindi in locale serve un tunnel verso la porta HTTPS del Backend (quella di `launchSettings.json`, qui 7064):

   ```powershell
   devtunnel user login   # una volta
   devtunnel host -p 7064 --protocol https --allow-anonymous   # oppure Dev Tunnels in Visual Studio
   dotnet user-secrets set "DocuSign:UrlWebhook" "https://<tunnel>/webhooks/docusign" --project Inlinea.AssoAste.Backend
   ```

   Tieni acceso il tunnel solo durante le prove (è un endpoint anonimo, protetto dalla sola firma HMAC).

**Produzione**: `.\Inlinea.AssoAste.Backend\scripts\imposta-segreti-docusign.ps1 -Produzione -CrmHost <host CRM di produzione> -FileOutput <file JSON fuori dal repo>` (accetta solo `account.docusign.com`). Lo script NON tocca gli user-secrets (le chiavi di produzione in locale farebbero partire buste vere): scrive i valori nel file indicato (rifiuta percorsi dentro il repo) come `{ "DocuSign": { ... } }`; copiali nella configurazione del server e cancella il file. Il file NON contiene `DocuSign:HmacKey` né `DocuSign:UrlWebhook` (punto 1 e 2): vanno impostati anche sul server, altrimenti il webhook rifiuta tutto (401) e le buste partono senza notifiche. È lo stesso account DocuSign del CRM: durante la transizione i flussi Power Automate ricevono anche le nostre buste.

Dal back-office, "Annulla busta" (con motivo, che DocuSign può mostrare al cliente) annulla una busta inviata e riporta il contratto a "da inviare".

**Email di firma (Configurazione › Impostazioni, solo Admin)**: sceglie chi spedisce al cliente l'email con cui firmare.
- **DocuSign**: l'email la spedisce DocuSign, con oggetto e testo (solo testo semplice) dal modello «Email della busta DocuSign», grafica e mittente DocuSign; il cliente firma con un clic.
- **AssoAste**: l'email la spedisce AssoAste con il modello «Invito alla firma del contratto (da AssoAste)», interamente modificabile; il cliente firma dal pulsante dell'email, senza accedere al sito, oppure da «Servizi acquistati» dopo l'accesso (dove può anche scaricare la copia firmata). DocuSign non invia nessuna email.
  - Il pulsante punta a `/firma/<codice>` del Backend (`DocuSign:UrlFirma`), lo stesso codice del link di pagamento: al clic il Backend chiede a DocuSign l'indirizzo di firma (dura pochi minuti, per questo non è nell'email) e reindirizza. Il link vale finché il contratto è in attesa di firma; dopo (firmato, pagato, busta annullata) il cliente vede "non più disponibile per la firma". Chi ha l'email può firmare, come con l'email di DocuSign. Il motivo per cui un link non apre la firma (codice inesistente, pratica non firmabile, cliente senza email) è nel log del Backend, livello Information.
  - Senza `DocuSign:UrlFirma` il pulsante porta all'area riservata (all'avvio il Backend avvisa).
  - All'avvio si creano solo i modelli email mancanti: dove il modello esiste già, in Modelli email usare «Ripristina» su «Invito alla firma del contratto (da AssoAste)», oppure, se è stato personalizzato, aggiungere a mano il pulsante con `{{Link.Firma}}`.
  - Poiché DocuSign non manda email, se si annulla la busta ("Annulla busta") DocuSign non avvisa il cliente: lo staff lo informi se serve.

**Ritorno dalla firma** (`/contrattofirmato` del sito, entrambi i canali quando si firma dal sito o dal pulsante): la pagina segue l'esito che DocuSign passa in `event`. Solo `signing_complete` mostra "Contratto firmato" (ed eventuale "Paga ora"); `cancel` ("Termina più tardi") mostra "Firma non completata", `decline` "Firma rifiutata", `session_timeout`/`ttl_expired` "Sessione di firma scaduta"; un esito diverso o assente "Firma non completata". In tutti i casi non firmati il cliente è invitato a riprovare dal pulsante nell'email o dall'area riservata.

Con il contratto inviato e non ancora pagato, il pulsante "Rimanda email di firma" (scheda richiesta) rispedisce l'email secondo il canale in uso. Prima dell'uso va applicata la migration `ImpostazioniCanaleFirma` (`Inlinea.AssoAste.Backend\scripts\aggiorna-db.ps1`).

### 7.2 Pagamento con carta (link Stripe)

**Tre strade di pagamento.** La scelta fatta dal cliente sul sito è solo un'indicazione: la conferma è dello staff, in "Invia per la firma".
- **Carta nella busta** (consigliata): il pagamento è nella busta DocuSign, il cliente firma e paga nello stesso passaggio.
- **Carta con link dopo la firma**: nessun pagamento nella busta; a firma completata il cliente riceve un link `/paga/<codice>` che apre una pagina Stripe Checkout (solo carta).
- **Bonifico**: il cliente paga fuori da Stripe e carica la contabile.

Quando usarle: la carta nella busta è la strada normale per chi paga con carta; il link serve quando il pagamento nella busta non va bene (es. il cliente vuole firmare subito e pagare dopo) o per recuperare un pagamento non arrivato; il bonifico per chi non vuole o non può usare la carta.

**Dove compare il link.** Con "Carta con link" l'email con il link parte da sola appena DocuSign notifica la firma. Dalla scheda richiesta, a contratto firmato e non pagato, il pulsante "Invia link di pagamento" lo (ri)spedisce, anche partendo da Bonifico o Carta (il metodo diventa "Carta con link"). Sul sito il cliente trova "Paga ora" in «Servizi acquistati» (area riservata, a contratto firmato) e nella pagina di ritorno dalla firma, solo se DocuSign segnala la firma completata.

**Configurazione** (valori solo nei user-secrets o nella configurazione del server, mai nel repo; senza di loro il Backend avvisa all'avvio):
1. `Stripe:SecretKey`: Dashboard Stripe in modalità **test**, Developers › API keys. Una chiave "restricted" (`rk_test_…`) limitata alle Checkout Sessions dovrebbe bastare, ma i permessi minimi sono da verificare in modalità test (creazione e scadenza della sessione) prima di usarla. In produzione la chiave live (`sk_live_…`/`rk_live_…`) va solo sul server.

   ```powershell
   $k = (Read-Host 'Chiave Stripe' -MaskInput).Trim(); if ($k -match '^(sk|rk)_test_' -and $k.Length -ge 32) { dotnet user-secrets set 'Stripe:SecretKey' $k --project Inlinea.AssoAste.Backend | Out-Null; "Salvata ($($k.Length) caratteri)" } else { "Errore: chiave non valida ($($k.Length) caratteri; deve iniziare con sk_test_ o rk_test_)" }
   ```
2. Webhook: in Dashboard, Developers › Webhooks › "Add endpoint" con URL `https://<backend>/webhooks/stripe` ed evento `checkout.session.completed`. Poi "Reveal" della Signing secret:

   ```powershell
   $k = (Read-Host 'Signing secret' -MaskInput).Trim(); if ($k.StartsWith('whsec_') -and $k.Length -ge 32) { dotnet user-secrets set 'Stripe:WebhookSecret' $k --project Inlinea.AssoAste.Backend | Out-Null; "Salvata ($($k.Length) caratteri)" } else { "Errore: segreto non valido ($($k.Length) caratteri; deve iniziare con whsec_)" }
   ```
3. `Stripe:UrlPagamento`: indirizzo pubblico di `/paga` del Backend, ad esempio `dotnet user-secrets set "Stripe:UrlPagamento" "https://<backend>/paga" --project Inlinea.AssoAste.Backend`.
4. Migration `PagamentoLinkStripe` (`Inlinea.AssoAste.Backend\scripts\aggiorna-db.ps1`).

Gli snippet qui e in 7.1 passano il segreto come argomento di `dotnet user-secrets set`: per un attimo è visibile nell'elenco dei processi locali. Va bene sulla propria macchina di sviluppo, non su un server condiviso.

**Prova in locale**: Stripe deve raggiungere il Backend, quindi serve un tunnel come in 7.1 (endpoint `https://<tunnel>/webhooks/stripe` in Dashboard in modalità test, `Stripe:UrlPagamento` = `https://<tunnel>/paga`). Carte di prova: `4242 4242 4242 4242` (pagamento riuscito), `4000 0027 6000 3184` (richiede 3D Secure); scadenza futura, CVC e CAP qualsiasi.

**Cose da sapere**
- Il pagamento si registra solo quando il webhook arriva con pagamento effettivamente incassato; un `checkout.session.completed` senza incasso viene solo scritto nel log (avviso) e non registra nulla.
- `/paga/<codice>` è una GET e a ogni visita fa scadere la sessione Checkout precedente: uno scanner di email che apre il link può far scadere una pagina che il cliente ha già aperta. Basta riaprire il link.
- Gli endpoint anonimi `/paga`, `/firma` e `/webhooks/*` hanno un limite per IP (10 al minuto per `/paga` e, separatamente, 10 per `/firma`; 60 per i webhook; oltre risponde 429) e i webhook rifiutano corpi oltre 256 KB (413). Il limite usa l'IP della connessione: se un domani si mette un reverse proxy davanti al Backend, va configurato `UseForwardedHeaders` con `KnownProxies`, altrimenti tutti i clienti appaiono con l'IP del proxy.
- Il log del Backend scrive solo i primi 6 caratteri del codice di `/paga`, ma i log di IIS (W3C) registrano l'URL completo: in produzione valutarne conservazione e accesso (con il codice si apre la pagina di pagamento, che mostra importo, servizi ed email del cliente).

---

## 8. Sito pubblico (`Inlinea.AssoAste.Web`)

Port del sito legacy (`..\Inlinea.AssoAste\Inlinea.AssoAste`, che resta com'è) su ASP.NET Core: stesse viste Razor, stessi URL, stessa SEO. Fase 1: home, pagine statiche, soluzioni, contatti, errori. Parla col Backend via HTTP con un token di servizio, non col DB.

**Asset** (una volta, e dopo ogni modifica a `src/` o alle viste: PurgeCSS legge i `.cshtml`):

```powershell
cd Inlinea.AssoAste.Web
npm ci
npm run build        # -> wwwroot/assets/dist (min.js, min.css) usati dal layout
```

**Segreti** (user-secrets del progetto Web; mai nel repo):

| Chiave | A cosa serve |
|---|---|
| `Backend:Token` | token di servizio del sito, con `allowedControllers` = `contact,incident,email,account` |
| `Recaptcha:SiteKey`, `Recaptcha:SecretKey` | reCAPTCHA v3 di Contatti, registrazione, magic link e recupero password (vuote = verifica saltata, come il legacy) |
| `Recaptcha:MinScore` | facoltativa, predefinita 0.5 |

`Backend:BaseUrl` è già in `appsettings.Development.json` (`https://localhost:7064/api/`).

`Sito:UrlBase` (Backend, lato server): URL https assoluto del sito, usato nei link delle email di accesso (magic link, attivazione, reset); in produzione è obbligatorio.

**Token di servizio**: lo emette il Backend a un utente elencato in `Auth:ServiceTokenAdmins` (user-secrets del Backend), con login Windows:

```powershell
$t = Invoke-RestMethod https://localhost:7064/auth/service-token -Method Post -UseDefaultCredentials -ContentType application/json `
  -Body '{"client":"sito-dev","controllers":["contact","incident","email","account"],"networks":["127.0.0.1","::1"],"giorni":90}'
dotnet user-secrets set "Backend:Token" $t.access_token --project Inlinea.AssoAste.Web
```

**Avvio**: `.\riavvia.ps1 -Solo Web` → https://localhost:7180 (il Backend serve per il form Contatti e per l'area personale).

**Area personale – account (fase 3a)**: login con password o con link via email, registrazione con attivazione, recupero password, profilo con consensi e cambio password. Gli utenti restano in `dbo.Anagrafica` (scritta dal Backend nello stesso formato del legacy, che continua a funzionare); le password del legacy vengono convertite al primo accesso.

- Prerequisiti: migration `AccountSito` e `AccountSitoEmail` applicate (`aggiorna-db.ps1`), token del sito con la risorsa `account`, `Sito:UrlBase` del Backend uguale all'URL del sito (in sviluppo `https://localhost:7180`, già in `appsettings.Development.json`).
- In sviluppo le email finiscono in `C:\Temp\assoaste-next\*.eml` (sezione 7): aprire il link da lì.
- Prova completa: Registrazione → email "Attiva il tuo account" → pulsante Attiva → Profilo (modifica dati e consensi) → Logout (menu utente) → `/Account/MagicLink` → email → pulsante Accedi → Logout → `/Account/RecoverPassword` → email → nuova password → Profilo. Poi login con un utente del legacy di cui si conosce la password: dopo l'accesso `crm.CredenzialeSito` ha la sua riga (password convertita) e il vecchio sito accetta ancora la stessa password.
- Servizi acquistati (fase 3b): `/ListaTicket`, dove si arriva dopo l'accesso. Il cliente vede le sue pratiche (stesso stato del back-office), scarica il contratto e carica la contabile del bonifico; una pratica di un altro cliente risponde "non trovata". Con il contratto inviato compare il pulsante "Firma contratto" (firma DocuSign nel sito, poi pagamento); la preistruttoria con la fase 4. Le pratiche sono quelle del contatto collegato all'utente (`Anagrafica.ContactId`).
- Regole: i link valgono una volta (accesso 15 minuti, reset 1 ora, attivazione 7 giorni) e si usano solo premendo il pulsante della pagina; i vecchi link con token del legacy portano a "Link non valido" con la proposta di un nuovo link; massimo 5 tentativi al minuto per IP sui form e 3 email di accesso per indirizzo ogni 15 minuti; le risposte non rivelano se un'email è registrata.

**Confronto con il legacy** (legacy avviato da Visual Studio su https://localhost:44311):

```powershell
.\Inlinea.AssoAste.Web\scripts\confronta-pagine.ps1 -Legacy https://localhost:44311 -Nuovo https://localhost:7180
```

Differenze attese in fase 1: i form delle pagine Soluzioni puntano a controller delle fasi successive (Ticket, AcquistoProdotti); il layout usa gli asset minificati (`assets/dist`) dove il legacy usa ancora quelli di sviluppo; le pagine d'errore non mostrano più messaggio e stack trace.

**Test**: `dotnet test Inlinea.AssoAste.Web.Tests -c Release`.

---

## 9. Problemi comuni

| Sintomo | Causa probabile | Rimedio |
|---|---|---|
| Il browser segnala certificato non valido su 7064 | certificato di sviluppo non fidato | `dotnet dev-certs https --trust`, poi riavvia il browser |
| Errore CORS nella console del browser | Client aperto su un indirizzo diverso da `http://localhost:5173`, oppure Backend non in `Development` | apri esattamente `http://localhost:5173`; non cambiare porta a Vite |
| `/auth/token` risponde 401 o il browser chiede utente e password | Negotiate non riesce (PC fuori dominio, o il browser non invia le credenziali Windows) | usa un PC nel dominio; se non basta prova il Backend sotto IIS Express/IIS |
| Il Client chiama `/auth/token` sul proprio indirizzo (5173) e riceve 404 | manca `VITE_API_URL` in `.env.local` | aggiungilo e riavvia `pnpm dev` |
| "Controllo Admin all'avvio non riuscito" nel log | DB non raggiungibile o migration mancanti | controlla `ConnectionStrings:AssoAste` e lancia `aggiorna-db.ps1` |
| "Nessun utente Admin e Auth:BootstrapAdmins vuoto" | nessun amministratore configurato | imposta `Auth:BootstrapAdmins:0` (vedi 2.1) |
| Ogni pagina dà 403 | il tuo account ha solo il ruolo `User` | aggiungilo a `Auth:BootstrapAdmins` prima del primo accesso, oppure fatti dare Admin da un altro Admin |
| `dotnet test` fallisce per file bloccati | Backend avviato in Debug | usa `-c Release` o ferma il Backend |
| La simulazione delle ricerche fallisce | segreti `OpenCluster:*` mancanti | lancia `imposta-segreti-opencluster.ps1` e riavvia il Backend |
| Il Backend non parte: "Configurare Email:Smtp:CartellaPickup…" | manca la configurazione email | in sviluppo c'è in `appsettings.Development.json`; in produzione imposta `Email:Smtp:Host` |
| Invio email: "Dirottamento di test attivo ma Email:Test:A vuoto" | ambiente non Production senza indirizzo di test | imposta `Email:Test:A` negli user-secrets (vedi sezione 7) |
| "Seed dei modelli email non riuscito" nel log | migration `ModelliEmail` non applicata | lancia `aggiorna-db.ps1` |
