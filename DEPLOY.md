# AssoAste Next: configurazione e deploy in produzione

Questo documento descrive **tutto ciò che va configurato** e **come si pubblica** in un ambiente server (collaudo o produzione). Per lo sviluppo locale vale il [README](README.md): qui lo si richiama solo dove serve.

> **Regola generale:** nessun valore reale (password, chiavi, token, stringhe di connessione) va nel repository. Sul server i valori stanno nella configurazione d'ambiente del sito IIS (vedi [§3.3](#33-dove-mettere-i-valori-sul-server)).

Indice:

1. [Architettura di produzione](#1-architettura-di-produzione)
2. [Prerequisiti del server](#2-prerequisiti-del-server)
3. [Come si impostano le variabili](#3-come-si-impostano-le-variabili)
4. [Database](#4-database)
5. [Backend: variabili](#5-backend-variabili)
6. [Backend: pubblicazione su IIS](#6-backend-pubblicazione-su-iis)
7. [Client (back-office React)](#7-client-back-office-react)
8. [Sito pubblico (`Inlinea.AssoAste.Web`)](#8-sito-pubblico-inlineaassoasteweb)
9. [Servizi esterni](#9-servizi-esterni)
10. [Import dal CRM (una tantum)](#10-import-dal-crm-una-tantum)
11. [Procedura del primo rilascio, passo per passo](#11-procedura-del-primo-rilascio-passo-per-passo)
12. [Rilasci successivi](#12-rilasci-successivi)
13. [Verifiche dopo il rilascio](#13-verifiche-dopo-il-rilascio)
14. [Rollback](#14-rollback)
15. [Particolarità e trappole note](#15-particolarità-e-trappole-note)
16. [Punti aperti da decidere prima del go-live](#16-punti-aperti-da-decidere-prima-del-go-live)

---

## 1. Architettura di produzione

| Componente | Progetto | Tecnologia | Chi lo usa | Esposizione |
|---|---|---|---|---|
| **Backend** | `Inlinea.AssoAste.Backend` | ASP.NET Core .NET 10, IIS in-process | Client (staff), Sito (server-to-server), DocuSign e Stripe (webhook), clienti (link `/paga`) | **Intranet + internet** (vedi sotto) |
| **Client** (back-office) | `Inlinea.AssoAste.Client` | SPA React statica (`dist/`) | Staff, con login di dominio | Intranet |
| **Sito pubblico** | `Inlinea.AssoAste.Web` | ASP.NET Core .NET 10 MVC, IIS in-process | Clienti | Internet |
| **Import** | `Inlinea.AssoAste.Import` | Console .NET 10 | Sviluppatore, una tantum | Nessuna (si lancia a mano) |
| **Database** | — | SQL Server, DB `ASSOASTE` | Backend e Import (il Sito **non** accede al DB) | Rete interna |

Flussi:

```
Staff (browser, dominio) ──Negotiate──▶ Backend /auth/token ──▶ JWT 8h
Staff (browser)          ──JWT───────▶ Backend /api/*, /incidenti/*
Sito pubblico (server)   ──service token JWT──▶ Backend /api/* (contact, incident, email, account, acquisto)
DocuSign                 ──HMAC──────▶ Backend /webhooks/docusign
Stripe                   ──firma─────▶ Backend /webhooks/stripe
Cliente (email)          ──link──────▶ Backend /paga/<codice> ──▶ Stripe Checkout
Backend                  ──────────▶ SQL Server, SMTP, DocuSign API, Stripe API, OpenCluster, WebAPI astegiudiziarie
```

**Conseguenza importante:** il Backend deve essere raggiungibile **da internet** almeno sui percorsi `/paga/*`, `/webhooks/docusign`, `/webhooks/stripe` (li chiamano clienti, DocuSign e Stripe), e **dalla rete interna** per lo staff (`/auth/*`, `/api/*`, `/incidenti/*`). Tutti gli altri endpoint richiedono comunque un JWT valido.

Percorsi esposti dal Backend (radice del sito):

| Percorso | Autenticazione |
|---|---|
| `/health` | anonimo → `{"status":"ok"}` |
| `/auth/token`, `/auth/service-token` | Windows (Negotiate) |
| `/auth/impersona` | JWT + permesso `accessi.impersona` |
| `/api/*`, `/incidenti/*` | JWT (staff) o service token (sito), secondo l'endpoint |
| `/paga/{codice}` | anonimo, limite 10 richieste/minuto per IP |
| `/webhooks/docusign`, `/webhooks/stripe` | anonimo + firma HMAC, limite 60/minuto per IP, corpo max 256 KB |
| `/openapi/v1.json` | **solo** in `Development` |

---

## 2. Prerequisiti del server

| Cosa | Dettaglio |
|---|---|
| Windows Server con IIS | Ruoli: *Web Server*, **Windows Authentication** (Sicurezza › Autenticazione di Windows), *Static Content* |
| **ASP.NET Core Hosting Bundle .NET 10** | Installa runtime + ASP.NET Core Module V2. Dopo l'installazione: `net stop was /y` e `net start w3svc` (o riavvio) |
| Server nel **dominio** | Necessario per il login Windows dello staff (Kerberos/NTLM) |
| Certificati TLS | Per tutti gli host pubblici (Backend, Sito) e per l'host del back-office. Il Backend rifiuta `Sito:UrlBase` non https |
| Accesso di rete in uscita | SQL Server, server SMTP, `account.docusign.com` + host REST DocuSign, `api.stripe.com`, OpenCluster, WebAPI astegiudiziarie, `www.google.com` (reCAPTCHA, dal Sito) |
| Cartella allegati | Percorso assoluto su disco (o share) con permesso **Modifica** all'identità del pool del Backend |
| Cartella log | Percorso assoluto con permesso **Modifica** alle identità dei pool di Backend e Sito |
| Licenza Aspose.Words | File `.lic` aziendale (lo stesso del legacy: `Inlinea.AssoAste.WebAPI\AsposeLicense\Aspose.Words.NET.lic`). Copre le versioni uscite fino al 14/07/2022: **non aggiornare** il pacchetto `Aspose.Words` oltre la 22.7.0 |
| Font | Se sul server manca Aptos (font di Office) i contratti usano Arial. Installare Aptos se si vuole la resa identica a Word |

Per la build (agente CI o PC di chi pubblica): .NET SDK 10, Node.js 24, pnpm 12 (`corepack enable`), npm (per gli asset del Sito), `dotnet-ef` 10 (solo per le migration).

---

## 3. Come si impostano le variabili

### 3.1 Nomi

I due progetti web usano la configurazione standard di ASP.NET Core. Una chiave `Sezione:Chiave` diventa:

| Dove | Forma | Esempio |
|---|---|---|
| JSON (`appsettings*.json`) | annidata | `{ "Stripe": { "SecretKey": "…" } }` |
| Variabile d'ambiente | doppio underscore | `Stripe__SecretKey` |
| Elemento di un elenco | indice | `Auth__BootstrapAdmins__0`, `Auth__BootstrapAdmins__1` |
| Stringa di connessione | come sopra | `ConnectionStrings__AssoAste` |

Ordine di precedenza (l'ultimo vince): `appsettings.json` → `appsettings.{Ambiente}.json` → user-secrets (**solo** in `Development`) → variabili d'ambiente.

### 3.2 Ambiente

`ASPNETCORE_ENVIRONMENT` **non impostato = `Production`**. In produzione lasciarlo vuoto o `Production`. Cosa cambia con l'ambiente:

| Comportamento | `Development` | Altro (`Staging`, collaudo…) | `Production` |
|---|---|---|---|
| user-secrets letti | sì | **no** | **no** |
| CORS per `http://localhost:5173` | sì | no | no |
| `/openapi/v1.json` | sì | no | no |
| Dirottamento email di test (`Email:Test:Attivo` non indicato) | **acceso** | **acceso** | spento |
| Pagine d'errore del Sito / HSTS | dettagliate | `/Error/500` + HSTS | `/Error/500` + HSTS |

> Per un ambiente di **collaudo** usare `ASPNETCORE_ENVIRONMENT=Staging`: le email vengono dirottate a `Email:Test:A` (obbligatorio, altrimenti ogni invio va in errore). In produzione **non** impostare `Email:Test:Attivo=true`.

### 3.3 Dove mettere i valori sul server

**Consigliato:** variabili d'ambiente del sito IIS salvate in `applicationHost.config` (non nel `web.config` della cartella, che ogni pubblicazione sovrascrive). Da prompt amministrativo:

```bat
%windir%\system32\inetsrv\appcmd.exe set config "AssoAste Backend" -section:system.webServer/aspNetCore /+"environmentVariables.[name='Jwt__SigningKey',value='<valore>']" /commit:apphost
```

Per modificare un valore esistente: prima rimuoverlo con `/-"environmentVariables.[name='Jwt__SigningKey']"`, poi riaggiungerlo. Dopo le modifiche riciclare il pool.

In alternativa (equivalente), Gestione IIS › sito › *Editor di configurazione* › `system.webServer/aspNetCore` › `environmentVariables`, scegliendo **ApplicationHost.config** in "Da:".

**Alternativa accettabile:** un file `appsettings.Production.json` creato a mano nella cartella del sito sul server, escluso dalla copia durante i rilasci, con ACL ristrette (amministratori + identità del pool). Non deve mai entrare nel repo.

Evitare: variabili d'ambiente di sistema (visibili a ogni processo del server) e `dotnet user-secrets` sul server (non vengono letti fuori da `Development`).

---

## 4. Database

### 4.1 Struttura

Un solo database, `ASSOASTE` (in sviluppo `DBSERVERAG-DEV`), con:

| Schema / tabella | Proprietario | Note |
|---|---|---|
| schema `crm` | Backend (migration EF) | richieste, contatti, prodotti, contratti, modelli email, credenziali sito, ecc. Sequence `crm.NumeroIncident` per i numeri di ticket |
| schema `accessi` | Backend (migration EF) | utenti, ruoli, permessi del back-office |
| `dbo.Anagrafica`, `dbo.Anagrafica_pwd`, `dbo.UserPrivacy` | legacy | **letta e scritta** dal Backend (account del sito), stesso formato del legacy, che continua a funzionare |
| `dbo.TipoConsenso`, `dbo.AnagraficaRicercaSalvata` | legacy | sola lettura |

Le tabelle `dbo.*` sono escluse dalle migration: il Backend non le crea né le modifica nello schema.

### 4.2 Account

Servono **due** account distinti:

1. **Account dell'applicazione** = identità del pool IIS del Backend (autenticazione integrata, la stringa di connessione non contiene password). Se il pool gira come `ApplicationPoolIdentity`, sul SQL Server l'accesso va concesso all'account computer `DOMINIO\NOMESERVER$`; con un account di servizio di dominio (o gMSA), a quell'account. Permessi minimi:
   - `SELECT, INSERT, UPDATE, DELETE` sugli schemi `crm` e `accessi`;
   - `UPDATE` sulla sequence `crm.NumeroIncident` (necessario per `NEXT VALUE FOR`);
   - `SELECT, INSERT, UPDATE` su `dbo.Anagrafica`, `dbo.Anagrafica_pwd`, `dbo.UserPrivacy`;
   - `SELECT` su `dbo.TipoConsenso`, `dbo.AnagraficaRicercaSalvata`.
   - **Non** deve poter creare/alterare oggetti.
2. **Account delle migration** (persona o DBA): `CREATE SCHEMA`, `CREATE TABLE`, `ALTER`, `ALTER` sulla sequence. Usato solo durante il rilascio.

Stringa di connessione dell'applicazione (esempio):

```
Server=<server sql>;Database=ASSOASTE;Integrated Security=true;TrustServerCertificate=true
```

`TrustServerCertificate=true` è quello usato oggi; se il SQL Server ha un certificato emesso da una CA fidata, toglierlo ed eventualmente aggiungere `Encrypt=true`.

### 4.3 Migration

Migration attuali (in ordine): `Iniziale`, `TicketNumberCrm`, `Accessi`, `ImpersonaPermesso`, `ModelliEmail`, `ProdottiPermesso`, `BundleProdotti`, `ClientiPermessi`, `ContrattoPagamenti`, `BolloFatturazione`, `AssegnazionePratiche`, `ModelloDocumento`, `AccountSito`, `AccountSitoEmail`, `ImpostazioniCanaleFirma`, `PagamentoLinkStripe`.

Si applicano **sempre prima** di pubblicare il nuovo Backend. Due modi:

```powershell
# A) direttamente, con l'account Windows di chi lancia (account delle migration)
.\Inlinea.AssoAste.Backend\scripts\aggiorna-db.ps1 -Server <server sql> -Database ASSOASTE

# B) consigliato in produzione: script SQL idempotente da far eseguire a un DBA
.\Inlinea.AssoAste.Backend\scripts\aggiorna-db.ps1 -SoloScript
#   -> %TEMP%\migrazioni-assoaste.sql
```

Dopo la migration `DestinatariStaff` configurare gli indirizzi in *Configurazione → Destinatari staff* e collegarli ai pacchetti: finché non è fatto **non parte nessuna notifica interna** (la chiave `Acquisto:DestinatariStaff` non esiste più).

Lo script è **idempotente** (`--idempotent`): applica solo le migration mancanti e si può rieseguire. Fare un **backup del DB** prima.

All'avvio il Backend:
- crea i **modelli email** mancanti con il testo originale (mai sovrascrive quelli esistenti); se la migration `ModelliEmail` manca, scrive un avviso nel log;
- controlla che esista almeno un Admin (in DB o in `Auth:BootstrapAdmins`), altrimenti scrive un avviso.

### 4.4 Numerazione dei ticket

Dopo l'import dal CRM (§10) le nuove richieste devono ripartire dopo l'ultimo ticket CRM. L'import stampa un `AVVISO` con il comando esatto, del tipo:

```sql
ALTER SEQUENCE [crm].[NumeroIncident] RESTART WITH <n>;
```

da eseguire con l'account delle migration (quello dell'applicazione non ha i diritti).

---

## 5. Backend: variabili

Legenda: **Obbl.** = senza questo valore il Backend non parte o la funzione non va; 🔒 = segreto.

### 5.1 Base

| Chiave (JSON) | Variabile d'ambiente | Obbl. | Valore in produzione | Note |
|---|---|---|---|---|
| `ConnectionStrings:AssoAste` | `ConnectionStrings__AssoAste` | **sì** | vedi §4.2 | Il valore in `appsettings.json` (`Server=.`) è solo un segnaposto |
| `Jwt:SigningKey` 🔒 | `Jwt__SigningKey` | **sì** (non parte) | almeno 32 caratteri casuali | **Diversa** da quella della vecchia WebAPI e da quella di sviluppo. Cambiarla invalida tutte le sessioni dello staff **e il token di servizio del Sito** (§8.3). Generazione: `[Convert]::ToBase64String((1..48 \| % { Get-Random -Max 256 }) -as [byte[]])` (meglio un generatore crittografico, es. `[Security.Cryptography.RandomNumberGenerator]::GetBytes(48)`) |
| `Jwt:Issuer` | `Jwt__Issuer` | no | `assoaste-backend` (già in `appsettings.json`) | Non cambiarlo senza riemettere i token |
| `Jwt:Audience` | `Jwt__Audience` | no | `assoaste-client` (già in `appsettings.json`) | idem |
| `Auth:BootstrapAdmins:N` | `Auth__BootstrapAdmins__0`, `__1`… | al primo avvio | `DOMINIO\utente` | Questi account sono Admin al primo accesso. Dopo che esiste un Admin in DB si possono togliere |
| `Auth:ServiceTokenAdmins:N` | `Auth__ServiceTokenAdmins__0`… | per il Sito | `DOMINIO\utente` | Chi può emettere token di servizio (§8.3). Vuoto = emissione disabilitata: dopo aver emesso il token del Sito conviene svuotarlo |
| `Allegati:Root` | `Allegati__Root` | **sì** in produzione | percorso **assoluto**, es. `D:\AssoAste\Allegati` | Predefinito `App_Data/allegati` dentro la cartella del sito: in produzione verrebbe cancellato a ogni rilascio. Deve essere la stessa cartella usata dall'Import |
| `Aspose:LicenzaWords` | `Aspose__LicenzaWords` | consigliato | percorso del `.lic` (assoluto o relativo alla cartella del sito) | Senza: i contratti PDF hanno la **filigrana di valutazione** (avviso nel log) |
| `Sito:UrlBase` | `Sito__UrlBase` | **sì** (non parte) | URL **https** del sito pubblico, es. `https://www.assoaste.it` | Unica origine dei link nelle email (magic link, attivazione, reset, area riservata) e del ritorno dalla firma DocuSign (`/contrattofirmato`) e da Stripe |
| `Acquisto:UrlBackOffice` | `Acquisto__UrlBackOffice` | consigliato | URL del Client, es. `https://backoffice.assoaste.it` | Per il link `…/#/richieste/<id>` nella notifica allo staff |
| `Astegiudiziarie:WebApi` | `Astegiudiziarie__WebApi` | **sì** | URL **di produzione** della WebAPI astegiudiziarie (chiave `AstegiudiziarieWebAPI` del `Web.config` del sito legacy), con `/` finale | ⚠️ Il predefinito in `appsettings.json` è `https://sviluppowebapi.astegiudiziarie.it/api/` (**sviluppo**) |
| `Serilog:WriteTo:0:Args:path` | `Serilog__WriteTo__0__Args__path` | consigliato | es. `D:\Logs\AssoAste\assoaste-.log` | Log giornaliero, 90 file conservati. Contiene il log di **audit** (impersonificazione): conservarlo |
| `Serilog:MinimumLevel:Default` | `Serilog__MinimumLevel__Default` | no | `Information` | |
| `AllowedHosts` | `AllowedHosts` | no | `*`, o gli host reali separati da `;` | |

### 5.2 Email

| Chiave | Variabile | Obbl. | Valore | Note |
|---|---|---|---|---|
| `Email:Smtp:Host` | `Email__Smtp__Host` | **sì** (non parte) | server SMTP | Il legacy usava `mailserver` (probabile relay interno: **da confermare**). In produzione `Email:Smtp:CartellaPickup` **non** deve essere impostata (vince sull'SMTP) |
| `Email:Smtp:Porta` | `Email__Smtp__Porta` | no | `25` predefinito | |
| `Email:Smtp:Sicurezza` | `Email__Smtp__Sicurezza` | no | `Auto` (predefinito), `Nessuna`, `StartTls`, `SslOnConnect` | |
| `Email:Smtp:Utente` | `Email__Smtp__Utente` | se il server lo richiede | | |
| `Email:Smtp:Password` 🔒 | `Email__Smtp__Password` | se il server lo richiede | | |
| `Email:CcnGenerale` | `Email__CcnGenerale` | no | indirizzi separati da `;` | Ccn aggiunto ai modelli che lo prevedono (quelli del sito, come nel legacy) |
| `Email:Test:Attivo` | `Email__Test__Attivo` | no | **non impostare** in produzione | Non indicato = acceso fuori da `Production` |
| `Email:Test:A` | `Email__Test__A` | in collaudo | indirizzo di test | Con il dirottamento acceso e questo vuoto ogni invio fallisce |
| `Email:Test:IncludiReali` | `Email__Test__IncludiReali` | no | `false` | |

### 5.3 DocuSign (firma del contratto)

| Chiave | Variabile | Obbl. | Note |
|---|---|---|---|
| `DocuSign:AuthServer` | `DocuSign__AuthServer` | sì | `account.docusign.com` in produzione (`account-d.docusign.com` è il demo). Senza schema |
| `DocuSign:IntegrationKey` | `DocuSign__IntegrationKey` | sì | |
| `DocuSign:UserId` | `DocuSign__UserId` | sì | utente impersonato con il JWT grant |
| `DocuSign:AccountId` | `DocuSign__AccountId` | sì | |
| `DocuSign:Scope` | `DocuSign__Scope` | no | predefinito `signature impersonation` |
| `DocuSign:PrivateKey` 🔒 | `DocuSign__PrivateKey` | sì | chiave RSA PEM con **a capo veri**. In una variabile d'ambiente gli a capo vanno conservati: più semplice metterla in `appsettings.Production.json` (§3.3) come stringa JSON con `\n` |
| `DocuSign:StripeGatewayId` | `DocuSign__StripeGatewayId` | per "Carta nella busta" | gateway Stripe collegato all'account DocuSign |
| `DocuSign:HmacKey` 🔒 | `DocuSign__HmacKey` | **sì** | Admin DocuSign › Connect › Connect Keys. HMAC deve essere **abilitato** nell'account. Senza: tutti i webhook rifiutati (401) |
| `DocuSign:UrlWebhook` | `DocuSign__UrlWebhook` | **sì** | `https://<backend pubblico>/webhooks/docusign`. Senza: le buste partono senza notifiche, lo stato non si aggiorna |

I primi sette valori si ricavano dal CRM di produzione con:

```powershell
.\Inlinea.AssoAste.Backend\scripts\imposta-segreti-docusign.ps1 -Produzione -CrmHost <host CRM produzione> -FileOutput C:\fuori-dal-repo\docusign-prod.json
```

Lo script accetta solo `account.docusign.com`, non tocca gli user-secrets locali e rifiuta percorsi dentro il repo. Copiare i valori sul server e **cancellare il file**. Richiede i segreti `Crm:*` (§10). `HmacKey` e `UrlWebhook` non sono nel file: vanno impostati a mano.

### 5.4 Stripe (pagamento con link)

| Chiave | Variabile | Obbl. | Note |
|---|---|---|---|
| `Stripe:SecretKey` 🔒 | `Stripe__SecretKey` | per il link di pagamento | chiave **live** (`sk_live_…` o restricted `rk_live_…` limitata alle Checkout Sessions: permessi minimi da verificare prima in test) |
| `Stripe:WebhookSecret` 🔒 | `Stripe__WebhookSecret` | sì | `whsec_…` dell'endpoint **live** (diverso da quello di test) |
| `Stripe:UrlPagamento` | `Stripe__UrlPagamento` | sì | `https://<backend pubblico>/paga` |

In Dashboard Stripe (modalità **live**): Developers › Webhooks › Add endpoint `https://<backend pubblico>/webhooks/stripe`, evento `checkout.session.completed`. Il Backend avvisa nel log all'avvio se manca una delle tre chiavi.

### 5.5 OpenCluster (simulazione ricerche salvate)

| Chiave | Variabile | Note |
|---|---|---|
| `OpenCluster:BaseUrl` | `OpenCluster__BaseUrl` | dal `Web.config` del sito legacy di **produzione** (`OpenCluster.BaseUrl`) |
| `OpenCluster:User` | `OpenCluster__User` | `OpenCluster.User` |
| `OpenCluster:Password` 🔒 | `OpenCluster__Password` | `OpenCluster.Password` |

Senza questi valori solo la simulazione delle ricerche fallisce; il resto funziona.

### 5.6 Riepilogo minimo per avviare il Backend

Senza queste il Backend **non parte**: `ConnectionStrings:AssoAste`, `Jwt:SigningKey`, `Sito:UrlBase` (https), `Email:Smtp:Host` (o `CartellaPickup`).
Senza queste parte ma **funzioni chiave non vanno**: `Allegati:Root`, `Auth:BootstrapAdmins`, `Astegiudiziarie:WebApi`, `DocuSign:*`, `Stripe:*`, `Aspose:LicenzaWords`, `Acquisto:*`.

---

## 6. Backend: pubblicazione su IIS

### 6.1 Build

```powershell
dotnet test Inlinea.AssoAste.Backend.Tests -c Release
dotnet publish Inlinea.AssoAste.Backend -c Release -o .\publish\backend
```

L'output contiene `web.config` generato (modulo `AspNetCoreModuleV2`, hosting **in-process**), la cartella `Modelli\` (modello Word del contratto, letto dalla cartella del sito) e le impaginazioni email incorporate nella DLL.

### 6.2 Pool applicazioni

| Impostazione | Valore |
|---|---|
| Versione .NET CLR | **Nessun codice gestito** |
| Modalità pipeline | Integrata |
| Identità | `ApplicationPoolIdentity` o account di servizio di dominio / gMSA (deve avere accesso al DB: §4.2) |
| **Carica profilo utente** | **True** (le chiavi DataProtection vengono salvate nel profilo; con False sono in memoria e si perdono a ogni riciclo) |
| Riciclo | come da standard aziendale; un riciclo non fa perdere sessioni (JWT) |

Un pool **dedicato** per il Backend e uno per il Sito.

### 6.3 Sito IIS

- Binding HTTPS sull'host del Backend; il Backend fa redirect da HTTP a HTTPS.
- **Autenticazione** del sito:
  - **Autenticazione anonima: Abilitata** (serve a `/paga`, webhook, `/health` e a tutte le chiamate con JWT);
  - **Autenticazione di Windows: Abilitata**, provider `Negotiate` poi `NTLM`.

  Il gestore `Negotiate` di ASP.NET Core, sotto IIS, delega a Windows Authentication di IIS: se questa è disabilitata `/auth/token` va in errore. L'autenticazione è richiesta solo da `/auth/token` e `/auth/service-token`.
- Se l'host del Backend è un nome DNS personalizzato e il pool gira con un account di dominio, registrare l'SPN per Kerberos (`setspn -S HTTP/<host> DOMINIO\account`); altrimenti si ricade su NTLM.
- Lato browser dello staff, l'host deve essere nell'area **Intranet locale** (o in `AuthServerAllowlist` per Chrome/Edge via GPO), altrimenti il browser chiede utente e password invece di usare il login di Windows.
- Cartella fisica: quella di pubblicazione. **Non** mettere `Allegati:Root` o i log dentro la cartella del sito.
- Variabili d'ambiente: §3.3 e §5.

### 6.4 Copia dei file

1. Mettere il sito offline: copiare un file `app_offline.htm` nella cartella del sito (ANCM ferma l'app e rilascia le DLL).
2. Copiare il contenuto di `publish\backend` (es. `robocopy .\publish\backend <cartella sito> /MIR /XF app_offline.htm appsettings.Production.json /XD logs App_Data`).
3. Togliere `app_offline.htm`.

`/MIR` cancella i file non presenti nella sorgente: le esclusioni `/XF` e `/XD` proteggono la configurazione del server e le eventuali cartelle locali.

---

## 7. Client (back-office React)

### 7.1 Variabile di build

| Variabile | Dove | Valore in produzione |
|---|---|---|
| `VITE_API_URL` | **momento della build** (viene scritta dentro i file JS) | vuota se Client e Backend stanno sullo stesso host; altrimenti l'URL del Backend senza `/` finale |

Non esistono variabili lette a runtime: per cambiare l'indirizzo del Backend si **ricompila**.

> ⚠️ La `dist/` tracciata nel repo è compilata in locale e contiene `https://localhost:7064` (preso da `.env.local`). **Non pubblicarla così com'è.** Ricompilare su una macchina senza `.env.local` (es. agente CI) oppure forzare il valore:
>
> ```powershell
> cd Inlinea.AssoAste.Client
> corepack enable
> pnpm install --frozen-lockfile
> $env:VITE_API_URL = ''          # le variabili d'ambiente vincono sui file .env*
> pnpm build                      # tsc -b + vite build -> dist/
> Remove-Item Env:VITE_API_URL
> ```
>
> Verifica: `Select-String -Path dist\assets\*.js -Pattern 'localhost'` non deve trovare nulla.

### 7.2 Hosting

- La SPA usa **hash routing** (`/#/richieste/…`): IIS non ha bisogno di regole di rewrite.
- Il contenuto di `dist/` è statico (`index.html`, `favicon.ico`, `assets/` con nomi con hash). Conviene servire `index.html` senza cache (`Cache-Control: no-cache`) e `assets/` con cache lunga.
- Il Client chiama il Backend su `<VITE_API_URL>/auth/token`, `/api/*`, `/incidenti/*`, `/auth/impersona`. Il login usa `credentials: 'include'` (sfida Negotiate).
- Il token JWT sta nel `sessionStorage` della scheda (durata 8 ore; "Visualizza come" 1 ora).

**Dove servire il Client è un punto aperto** (§16.1): oggi il Backend non serve file statici e in produzione non abilita CORS, quindi nessuna delle due configurazioni possibili funziona senza una piccola modifica al codice.

---

## 8. Sito pubblico (`Inlinea.AssoAste.Web`)

Port su ASP.NET Core del sito legacy MVC: stesse viste, stessi URL. Non accede al DB: parla col Backend via HTTP con un **token di servizio**.

### 8.1 Variabili

| Chiave | Variabile | Obbl. | Valore | Note |
|---|---|---|---|---|
| `Backend:BaseUrl` | `Backend__BaseUrl` | **sì** | `https://<backend>/api/` | **Con** `/api/` e `/` finale: le chiamate sono relative (`contact?filter=…`). Può essere l'indirizzo interno del Backend |
| `Backend:Token` 🔒 | `Backend__Token` | **sì** | token di servizio (§8.3) | |
| `Recaptcha:SiteKey` | `Recaptcha__SiteKey` | consigliato | chiave reCAPTCHA v3 di produzione (dal `Web.config` legacy) | Vuote = verifica saltata (come il legacy): form Contatti, registrazione, magic link, recupero password senza protezione antibot |
| `Recaptcha:SecretKey` 🔒 | `Recaptcha__SecretKey` | consigliato | | |
| `Recaptcha:MinScore` | `Recaptcha__MinScore` | no | `0.5` predefinito | |
| `Serilog:WriteTo:0:Args:path` | `Serilog__WriteTo__0__Args__path` | consigliato | es. `D:\Logs\AssoAste\sito-.log` | |
| `AllowedHosts` | `AllowedHosts` | no | `*` o gli host reali | |

### 8.2 Build e pubblicazione

```powershell
cd Inlinea.AssoAste.Web
npm ci
npm run build                 # webpack -> wwwroot/assets/dist (tracciata); PurgeCSS legge i .cshtml
cd ..
dotnet test Inlinea.AssoAste.Web.Tests -c Release
dotnet publish Inlinea.AssoAste.Web -c Release -o .\publish\web
```

Rifare `npm run build` dopo ogni modifica a `src/` **o alle viste** (PurgeCSS toglie le classi CSS non usate nei `.cshtml`).

Pool e copia come §6.2 e §6.4 (pool dedicato, *Carica profilo utente* = **True**: le chiavi DataProtection proteggono il cookie di accesso dei clienti; con False ogni riciclo li disconnette). Autenticazione IIS: **solo anonima** (il Sito ha il suo login a cookie).

Comportamenti già implementati: redirect 301 `/Page/xxx` → `/xxx`, cache pubblica 30 giorni sugli statici (link con `?v=`), pagine d'errore `/Error/{codice}`, limite di 5 richieste/minuto per IP sui form di accesso.

### 8.3 Token di servizio del Sito

Lo emette il Backend, solo a un utente elencato in `Auth:ServiceTokenAdmins`, con login Windows. Da un PC nel dominio, con l'utente autorizzato:

```powershell
$t = Invoke-RestMethod https://<backend>/auth/service-token -Method Post -UseDefaultCredentials -ContentType application/json `
  -Body '{"client":"sito-prod","controllers":["contact","incident","email","account","acquisto"],"networks":["<IP del server del Sito>"],"giorni":365}'
# $t.access_token -> Backend__Token del Sito (non stamparlo, non salvarlo in file)
```

| Campo | Significato |
|---|---|
| `controllers` | risorse ammesse: `contact`, `incident`, `email`, `account` (area personale) e `acquisto` (acquisto dal sito, quando verrà attivato). Altre risorse esistenti: `incidenti`, `preistruttoria`, `offerente`, `caseproduct` |
| `networks` | IP o reti CIDR **da cui** il Backend accetta il token, visti come IP della connessione (non `X-Forwarded-For`). Se Sito e Backend sono sullo stesso server: `127.0.0.1`, `::1` o l'IP del server, secondo come il Sito risolve l'host del Backend |
| `giorni` | durata, 1–3650. **Annotare la scadenza**: a token scaduto contatti, registrazioni e area personale smettono di funzionare |

Il token è firmato con `Jwt:SigningKey`: se la chiave cambia, va riemesso. Dopo l'emissione, svuotare `Auth:ServiceTokenAdmins` se non serve più.

---

## 9. Servizi esterni

| Servizio | Cosa configurare fuori dal codice | Riferimento |
|---|---|---|
| **DocuSign** (account di produzione, lo stesso del CRM) | Connect Key HMAC, HMAC abilitato; il webhook è indicato per busta dal Backend (`DocuSign:UrlWebhook`), non serve una configurazione Connect globale | §5.3 |
| **Stripe** (live) | Endpoint webhook `https://<backend>/webhooks/stripe`, evento `checkout.session.completed`; chiave API | §5.4 |
| **SMTP** | relay che accetti il server del Backend come mittente; SPF/DKIM del dominio mittente | §5.2 |
| **OpenCluster** | credenziali di produzione | §5.5 |
| **WebAPI astegiudiziarie** | URL di produzione | §5.1 |
| **Google reCAPTCHA v3** | dominio del nuovo sito tra quelli ammessi della chiave | §8.1 |
| **Firewall / reverse proxy** | internet → Backend su `/paga/*` e `/webhooks/*`; internet → Sito; intranet → Backend e Client | §1 |

Durante la transizione DocuSign è condiviso con il CRM: i flussi Power Automate del CRM ricevono anche le notifiche delle nostre buste.

---

## 10. Import dal CRM (una tantum)

Copia **tutto** il CRM Dynamics nello schema `crm`. Legge il CRM solo in lettura, è rilanciabile (aggiorna senza duplicare). Si lancia da un PC di sviluppo, non dal server.

**Solo su decisione esplicita** e verso un DB che **non ha mai ricevuto dati della sandbox** (l'import rifiuta di mescolare due organizzazioni).

Configurazione (user-secrets condivisi con il Backend, `UserSecretsId` identico; in alternativa variabili d'ambiente):

| Chiave | Note |
|---|---|
| `Crm:TenantId`, `Crm:ClientId`, `Crm:ClientSecret` 🔒 | app Entra della vecchia WebAPI: `scripts\imposta-segreti-crm.ps1 -SandboxHost <host sandbox>` |
| `Crm:SandboxHost` | host della sandbox. Qualunque altro host (es. produzione) va **riscritto a mano** per conferma |
| `ConnectionStrings:AssoAste` | DB di **destinazione** (per la produzione: impostarla temporaneamente come variabile d'ambiente della sessione, poi rimuoverla) |
| `Allegati:Root` o `--allegati <cartella>` | percorso assoluto; **la stessa cartella** di `Allegati:Root` del Backend di produzione (anche una share UNC) |

```powershell
dotnet run --project Inlinea.AssoAste.Import -c Release -- --crm https://<org>.crm4.dynamics.com --allegati <cartella> --prova   # controlla, non scrive
dotnet run --project Inlinea.AssoAste.Import -c Release -- --crm https://<org>.crm4.dynamics.com --allegati <cartella>           # importa
```

Esce con codice 1 se ci sono scarti o avvisi. Alla fine eseguire l'`ALTER SEQUENCE` stampato (§4.4). Dettagli nel README, sez. 6.

---

## 11. Procedura del primo rilascio, passo per passo

**Preparazione (giorni prima)**

1. Decidere i punti aperti del §16 (soprattutto l'hosting del Client).
2. Server: Hosting Bundle .NET 10, Windows Authentication di IIS, certificati, cartelle allegati e log con i permessi (§2).
3. DNS e firewall per gli host di Backend, Client e Sito (§1, §9).
4. DB: account dell'applicazione con i permessi del §4.2; backup.
5. Raccogliere i valori di produzione: dal `Web.config` legacy (OpenCluster, reCAPTCHA, `AstegiudiziarieWebAPI`), da DocuSign (script del §5.3 + HMAC), da Stripe live (chiave + endpoint webhook), SMTP, licenza Aspose.
6. Generare `Jwt:SigningKey` nuova.

**Rilascio**

7. Migration: `aggiorna-db.ps1 -SoloScript` → esecuzione da parte del DBA (§4.3).
8. Import dal CRM di produzione, se previsto ora (§10), quindi `ALTER SEQUENCE` (§4.4).
9. Backend: build, pool, sito IIS, variabili (§5, §6). Avviarlo e controllare `/health` e il log (§13).
10. Accedere al back-office con un account di `Auth:BootstrapAdmins`; assegnare i ruoli agli altri utenti.
11. Primo avvio, da fare una volta: in *Configurazione › Modelli email* caricare `AA-condizioni-generali-di-servizio.pdf` (repo legacy, `Inlinea.AssoAste\Helpers\Templates`) come allegato del modello "Conferma richiesta e firma contratto"; in *Configurazione › Impostazioni* scegliere il canale dell'email di firma (DocuSign o AssoAste).
12. Emettere il token di servizio del Sito (§8.3).
13. Client: build con `VITE_API_URL` corretta e pubblicazione (§7).
14. Sito: build asset, publish, pool, variabili (§8).
15. Verifiche complete (§13), poi switch del traffico (DNS/binding) dal legacy al nuovo.

---

## 12. Rilasci successivi

1. Leggere i commit dal rilascio precedente: nuove migration? nuove chiavi di configurazione (cercare avvisi nuovi in `Program.cs`)?
2. Backup DB → migration (§4.3).
3. Backend: `app_offline.htm` → copia → rimozione (§6.4).
4. Client: ricompilare **sempre** (mai la `dist/` del repo senza verificarla, §7.1) e copiare `dist/`.
5. Sito: `npm run build` se sono cambiati `src/` o viste, publish, copia.
6. Verifiche (§13).

Ordine: DB → Backend → Client/Sito. Le migration devono essere compatibili con il Backend ancora in esercizio per i pochi minuti del rilascio.

---

## 13. Verifiche dopo il rilascio

**Backend**

- `https://<backend>/health` → `{"status":"ok"}`.
- Nel log **non** devono comparire:
  - `Controllo Admin all'avvio non riuscito` (DB irraggiungibile o migration mancanti);
  - `Nessun utente Admin e Auth:BootstrapAdmins vuoto`;
  - `Seed dei modelli email non riuscito`;
  - `Licenza Aspose non trovata`;
  - `DocuSign:HmacKey mancante`, `DocuSign:UrlWebhook mancante`;
  - `Stripe:SecretKey mancante`, `Stripe:WebhookSecret mancante`, `Stripe:UrlPagamento mancante`.
- `https://<backend>/openapi/v1.json` deve dare **404** (conferma che non si è in `Development`).

**Back-office**

- Login di dominio senza richiesta di password; elenco e scheda richieste; *Clienti › Utenti registrati*; simulazione di una ricerca salvata (OpenCluster).
- Generazione di un contratto PDF: nessuna filigrana di valutazione.

**Sito**

- Home e pagine statiche; un vecchio URL `/Page/xxx` fa 301.
- Form Contatti: crea contatto/richiesta e invia l'email (verifica SMTP reale).
- Registrazione → email di attivazione con link sul **dominio di produzione** (`Sito:UrlBase`) → profilo → logout → magic link → recupero password.
- Login con un utente del legacy (la password viene convertita, il legacy continua ad accettarla).

**Integrazioni**

- DocuSign: inviare una busta di prova, firmare, verificare che lo stato si aggiorni (webhook) e che la copia firmata sia scaricabile.
- Stripe: con un pagamento reale di importo minimo (o in un ambiente di collaudo in modalità test) verificare che il webhook registri il pagamento.

---

## 14. Rollback

- **Codice**: conservare la cartella del rilascio precedente; ripristinarla con la stessa procedura `app_offline.htm` + copia.
- **DB**: le migration EF non si annullano con lo script idempotente. Per tornare indietro: ripristino del backup fatto prima del rilascio, oppure script di down generato a mano (`dotnet ef migrations script <Corrente> <Precedente>`) controllato da un DBA.
- **Go-live**: finché il traffico non è stato spostato, il legacy (sito MVC + vecchia WebAPI + CRM) è intatto e basta non fare lo switch. **Dopo** lo switch, le richieste create nel nuovo sistema **non** esistono nel CRM: tornare al CRM significa perderle o riportarle a mano. Le modifiche agli account del sito (`dbo.Anagrafica`) restano invece compatibili con il legacy.

---

## 15. Particolarità e trappole note

1. **`dist/` del Client nel repo contiene `localhost:7064`** (da `.env.local`): ricompilare sempre per la produzione (§7.1).
2. **`Astegiudiziarie:WebApi` predefinito punta allo sviluppo**: impostarlo esplicitamente (§5.1).
3. **`ConnectionStrings:AssoAste` in `appsettings.json` è `Server=.`**: va sempre sovrascritta.
4. **user-secrets non valgono sul server**: sono letti solo in `Development`. Tutto ciò che in sviluppo sta negli user-secrets va ripetuto nelle variabili del sito IIS.
5. **Ambiente diverso da `Production` = email dirottate** a `Email:Test:A` (e se manca, ogni invio fallisce). In produzione non impostare `ASPNETCORE_ENVIRONMENT` a `Staging`/`Development`.
6. **`Email:Smtp:CartellaPickup` vince su `Host`**: se rimane impostata in produzione le email finiscono in una cartella e nessuno le riceve.
7. **`Sito:UrlBase` deve essere https assoluto**, altrimenti il Backend non parte (validazione all'avvio).
8. **`Jwt:SigningKey`**: cambiarla disconnette lo staff e **invalida il token del Sito**. Deve essere diversa da quella della vecchia WebAPI (i token di uno non devono valere sull'altro).
9. **Token di servizio con scadenza e IP vincolati**: annotare la scadenza; se cambia l'IP del server del Sito il Backend risponde 403 ("Indirizzo di provenienza non abilitato").
10. **Reverse proxy**: i limiti per IP (`/paga`, webhook, form del Sito) e il vincolo `networks` del token usano l'IP della connessione. Con un proxy davanti, tutti i client sembrano il proxy: va configurato `UseForwardedHeaders` con `KnownProxies` (oggi non presente nel codice).
11. **Log IIS e `/paga/<codice>`**: il log del Backend maschera il codice (primi 6 caratteri), ma il log W3C di IIS registra l'URL completo. Chi ha il codice apre la pagina di pagamento (importo, servizi, email del cliente): limitare accesso e conservazione dei log IIS.
12. **`/paga/<codice>` fa scadere la sessione Stripe precedente** a ogni apertura: uno scanner antispam che apre il link può invalidare la pagina già aperta dal cliente; basta riaprire il link.
13. **Pagamento registrato solo con incasso effettivo**: un `checkout.session.completed` senza incasso è solo un avviso nel log.
14. **Allegati**: `Allegati:Root` relativo = dentro la cartella del sito = cancellato da `robocopy /MIR`. Usare sempre un percorso assoluto fuori dal sito, lo stesso per Backend e Import.
15. **Aspose.Words fermo alla 22.7.0** per la licenza; `SkiaSharp` e `Microsoft.OpenApi` sono forzati a versioni corrette per vulnerabilità note. Non aggiornarli alla cieca.
16. **Windows Authentication di IIS** deve essere abilitata insieme all'anonima; senza, `/auth/token` fallisce. Il browser deve considerare l'host del Backend "intranet" per inviare le credenziali senza chiederle.
17. **DataProtection**: con *Carica profilo utente* = False le chiavi sono in memoria: a ogni riciclo i clienti del Sito vengono disconnessi. Se un giorno ci saranno più server, le chiavi vanno condivise.
18. **DocuSign condiviso con il CRM** durante la transizione: i flussi Power Automate vedono anche le buste del nuovo sistema.
19. **Annullare una busta con canale email "AssoAste"**: DocuSign non avvisa il cliente; lo staff deve farlo.
20. **Numeri di ticket**: dopo l'import serve l'`ALTER SEQUENCE`, altrimenti i nuovi ticket collidono con quelli del CRM.
21. **Tabelle legacy `dbo.Anagrafica`/`AnagraficaRicercaSalvata`**: nomi e tipi delle colonne non ancora verificati sul DB di produzione; controllarli prima del go-live (`INFORMATION_SCHEMA.COLUMNS`) confrontandoli con `Data/LegacyEntities.cs`.
22. **Endpoint `/incidenti/*` senza prefisso `/api`**: se davanti al Backend si mettono regole per percorso (proxy, firewall applicativo), includerli.

---

## 16. Punti aperti da decidere prima del go-live

### 16.1 Hosting del Client

Il Client chiama il Backend su `<VITE_API_URL>/…`. Oggi:
- il Backend **non** serve file statici (nessun `UseStaticFiles`);
- il CORS è abilitato **solo** in `Development` e solo per `http://localhost:5173`.

Opzioni:

| Opzione | Come | Modifica al codice |
|---|---|---|
| **A. Stesso host** (consigliata) | Copiare `dist/*` in `wwwroot/` del Backend pubblicato; `VITE_API_URL` vuota. Il back-office è servito dallo stesso host del Backend | `app.UseDefaultFiles(); app.UseStaticFiles();` in `Program.cs` |
| B. Host separati | Client su un suo sito IIS statico, `VITE_API_URL=https://<backend>` | CORS in produzione per l'origine del Client, con `AllowCredentials` (serve a `/auth/token`) |
| C. Reverse proxy (IIS ARR) | Il sito del Client inoltra `/api`, `/auth`, `/incidenti` al Backend | Nessuna nel codice, ma Negotiate attraverso il proxy e gli IP reali (§15.10) diventano più delicati |

Con l'opzione A l'host del Backend serve anche il back-office: se è esposto su internet (per `/paga` e webhook), valutare se pubblicare su internet solo quei percorsi.

### 16.2 Altri punti

- **SMTP di produzione**: host, porta, sicurezza e credenziali da confermare (il legacy usava `mailserver`); invio reale non ancora verificato.
- **Endpoint `POST /api/email/invia` e `POST /api/acquisto`** con un vero token di servizio: non ancora verificati.
- **Upload/download degli allegati dal browser**: non ancora verificati.
- **Permessi minimi della chiave Stripe restricted**: da verificare in modalità test.
- **CI/CD Azure DevOps**: previsto, non ancora fatto. La pipeline dovrebbe eseguire: `dotnet test` (Backend e Web), `dotnet publish` Backend e Web, `corepack enable && pnpm install --frozen-lockfile && pnpm build` per il Client (senza `.env.local`), `npm ci && npm run build` per il Sito, `aggiorna-db.ps1 -SoloScript` come artefatto per il DBA.
- **Deploy parallelo al legacy** con switch e rollback (fase 6 del piano): definire host, data e chi fa lo switch.
