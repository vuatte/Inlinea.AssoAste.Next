// VITE_API_URL vuoto in produzione (stesso dominio del backend); in sviluppo es. https://localhost:7064.
const base: string = import.meta.env.VITE_API_URL ?? ''

// shortcut: il token sta in sessionStorage (una scheda), non in cookie httpOnly; upgrade se serve resistenza a XSS.
let token: string | null = sessionStorage.getItem('token')

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

/** Login AD: il browser risponde alla sfida Negotiate con le credenziali Windows. */
export async function login(): Promise<void> {
  const r = await fetch(`${base}/auth/token`, { method: 'POST', credentials: 'include' })
  if (!r.ok) throw new ApiError(r.status, 'Accesso non riuscito con le credenziali di dominio.')
  token = (await r.json()).access_token as string
  sessionStorage.setItem('token', token)
}

/** Dimentica il token di questa scheda. Il login di dominio è SSO: non c'è una sessione Windows da chiudere. */
export function logout(): void {
  token = null
  sessionStorage.removeItem('token')
  sessionStorage.removeItem('token_originale')
}

/** "Visualizza come": il token dell'Admin resta in `token_originale`, quello restituito dal Backend diventa attivo. In caso di errore il token corrente non cambia. */
export async function impersona(account: string): Promise<void> {
  // retry=false: un 401 non deve far ripartire il login di dominio durante l'operazione
  const r = await api<{ access_token: string }>('/auth/impersona', { method: 'POST', body: JSON.stringify({ account }) }, false)
  sessionStorage.setItem('token_originale', token!)
  token = r.access_token
  sessionStorage.setItem('token', token)
}

export const staImpersonando = (): boolean => sessionStorage.getItem('token_originale') !== null

// Lo store registra qui cosa fare quando l'impersonificazione scade (evita che api.ts dipenda dallo store).
let scadutaCb: (() => void) | null = null
export function alScadereImpersonificazione(cb: () => void): void { scadutaCb = cb }

/** Ripristina il token originale; senza token salvato si ricade sul login di dominio (utente reale). */
export function terminaImpersonificazione(): void {
  const originale = sessionStorage.getItem('token_originale')
  sessionStorage.removeItem('token_originale')
  token = originale
  if (originale) sessionStorage.setItem('token', originale)
  else sessionStorage.removeItem('token')
}

export async function api<T>(path: string, init: RequestInit = {}, retry = true): Promise<T> {
  const r = await chiama(path, { ...init, headers: { 'Content-Type': 'application/json', ...init.headers } }, retry)
  return (r.status === 204 ? undefined : await r.json()) as T
}

/** POST multipart (caricamento file): niente Content-Type, lo imposta il browser con il boundary. */
export async function apiForm<T>(path: string, form: FormData): Promise<T> {
  const r = await chiama(path, { method: 'POST', body: form }, true)
  return (r.status === 204 ? undefined : await r.json()) as T
}

/** File con il token (per scaricarlo o mostrarlo): GET, oppure POST JSON se c'è `body` (es. anteprima di un testo non salvato). */
export async function apiBlob(path: string, body?: unknown): Promise<Blob> {
  const init: RequestInit = body === undefined ? {} : { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }
  return (await chiama(path, init, true)).blob()
}

async function chiama(path: string, init: RequestInit, retry: boolean): Promise<Response> {
  if (!token) await login()
  const r = await fetch(`${base}${path}`, {
    ...init,
    headers: { ...init.headers, Authorization: `Bearer ${token}` },
  })
  if (r.status === 401 && retry) {
    if (staImpersonando()) {
      // Token di impersonificazione scaduto: NON si riesegue la richiesta (sarebbe fatta come Admin mentre la UI mostra l'altro utente).
      terminaImpersonificazione()
      scadutaCb?.()
      throw new ApiError(401, 'Impersonificazione scaduta: sei tornato al tuo utente.')
    }
    token = null
    sessionStorage.removeItem('token')
    return chiama(path, init, false)
  }
  if (!r.ok) {
    const body = await r.json().catch(() => null)
    throw new ApiError(r.status, body?.detail ?? body?.message ?? `Errore ${r.status}`)
  }
  return r
}

export interface Me { account: string; nome: string | null; ruoli: string[]; permessi: string[]; impersonatoDa: string | null }
export interface Stato { id: number; codice: string; nome: string; finale: boolean }
export interface RichiestaRiga {
  id: string; ticket: string; titolo: string | null; statoId: number; stato: string
  creatoIl: string; pagamento: string | null; contratto: string | null; contatto: string; contattoId: string
  email: string | null; assegnatari: Assegnatario[]
}
/** Conteggi per le schede: tutte/perStato con il filtro testo e assegnatario correnti (non lo stato); mie = assegnate a me. */
export interface Elenco { total: number; items: RichiestaRiga[]; conteggi: { tutte: number; mie: number; perStato: { statoId: number; n: number }[] } }
export interface Assegnatario { account: string; nome: string }
export interface AllegatoAttivita { id: string; nomeFile: string; mime: string | null; dimensione: number }
export interface Attivita {
  id: string; tipo: string; direzione: string | null; autore: string | null
  data: string; oggetto: string | null; corpo: string | null; origine: string
  allegati: AllegatoAttivita[]
}
export interface Dettaglio {
  id: string; ticket: string; titolo: string | null; descrizione: string | null; statoId: number; stato: string; creatoIl: string
  pagamento: string | null; preferenzaPagamento: string | null; metodoPagamento: string | null
  contratto: string | null; notificaPostFirma: string | null
  tribunale: string | null; numeroProcedura: string | null; annoProcedura: string | null; lotto: string | null; idAsta: string | null
  contatto: { id: string; nome: string | null; cognome: string | null; ragioneSociale: string | null; email: string | null; cellulare: string | null; pec: string | null }
  /** sconto = percentuale; importo = prezzo × quantità meno lo sconto (IVA esclusa). */
  righe: { id: string; nome: string; prezzo: number; aliquotaIva: number; sconto: number; quantita: number; importo: number }[]
  /** Calcolati dal Backend come per contratto e Stripe; imponibile già al netto dello sconto (euro) sulla richiesta. */
  totali: { imponibile: number; sconto: number; iva: number; totale: number }
  azioni: string[]
  /** Staff che segue la pratica, alla pari, ordinato per nome. */
  assegnatari: (Assegnatario & { assegnatoIl: string })[]
}

// Ricerche salvate (Backend: Features/RicercheSalvate). Nomi JSON = camelCase del Backend (Results.Ok, opzioni Web).
export interface UtenteRicerche {
  idAnagrafica: number; nome: string | null; cognome: string | null; email: string | null
  telefono: string | null; numeroRicerche: number; ultimaVisualizzazione: string | null; attivo: boolean
}
export interface ElencoUtentiRicerche { total: number; items: UtenteRicerche[] }
export interface RicercaSalvata {
  id: number; descrizione: string | null; dataInserimento: string | null; ultimaVisualizzazione: string | null
  notificheMail: boolean | null; parametri: { etichetta: string; valore: string }[] | null
}
export interface SchedaUtente {
  idAnagrafica: number; nome: string | null; cognome: string | null; email: string | null; telefono: string | null
  codiceFiscale: string | null; username: string | null; attivo: boolean | null; dataCreazione: string | null
  ricerche: RicercaSalvata[]
}
// AnnuncioDto di OpenCluster, serializzato dal Backend in camelCase (solo total_count mantiene il nome per JsonPropertyName).
export interface Annuncio {
  id: number | null; lotto: string | null; tribunale: string | null; numeroProcedura: string | null; annoProcedura: string | null
  tipologiaBene: string | null; descrizione: string | null; prezzoBase: number | null; dataVendita: string | null; comune: string | null
  link: string | null
}
export interface Simulazione { total: number; rows: Annuncio[] }

// Accessi (Backend: Features/Accessi). Tutti gli endpoint richiedono il permesso accessi.gestisci.
export interface UtenteAccesso {
  id: string; account: string; nomeVisualizzato: string | null; attivo: boolean; ultimoAccesso: string | null; ruoloIds: string[]
}
export interface RuoloAccesso { id: string; nome: string; descrizione: string | null; sistema: boolean; permessi: string[] }
export interface PermessoCatalogo { codice: string; gruppo: string; etichetta: string }
export interface RuoloInput { nome: string; descrizione: string | null; permessi: string[] }

// Catalogo prodotti (Backend: Features/Prodotti, permesso prodotti.gestisci).
// Bundle = prodotto con componenti; il suo prezzo è Prezzo, non la somma dei componenti.
export interface ComponenteProdotto { prodottoId: string; quantita: number }
export interface ProdottoInput { nome: string; tipoPacchetto: number | null; prezzo: number; aliquotaIva: number; attivo: boolean; componenti: ComponenteProdotto[]
  richiedeBollo: boolean; bolloDigitale: boolean
  /** Destinatari staff notificati; in scrittura null = invariati, [] = nessuno. */
  destinatariStaffIds?: string[] | null }
export interface Prodotto extends ProdottoInput { id: string; daCrm: boolean; destinatariStaff: string[] }

// Scheda cliente (Backend: Features/Clienti, permessi clienti.visualizza / clienti.modifica). Si modifica solo il Contatto.
export interface ClienteInput {
  nome: string | null; cognome: string | null; ragioneSociale: string | null; partitaIva: string | null; codiceFiscale: string | null
  codiceSdi: string | null; email: string | null; pec: string | null; cellulare: string | null; telefono: string | null
  indirizzo: string | null; comune: string | null; cap: string | null; provincia: string | null; tipoCliente: number | null; attivo: boolean
}
export interface SchedaCliente {
  contatto: ClienteInput & { id: string; daCrm: boolean }
  richieste: { id: string; ticket: string; titolo: string | null; stato: string; creatoIl: string; pagamento: string | null; contratto: string | null }[]
  /** idAnagrafica: account del sito, apre le sue ricerche salvate. */
  areaPersonale: { disponibile: boolean; presente: boolean; username: string | null; attivo: boolean | null; dataCreazione: string | null; idAnagrafica: number | null }
}

/** Etichette leggibili per stati di contratto/pagamento e metodi (valori = nomi enum del Backend). */
export const etichettePagamento: Record<string, string> = {
  DaPagare: 'Da pagare', ContabileDaVerificare: 'Contabile da verificare', Pagato: 'Pagato', ContabileRespinta: 'Contabile respinta',
  Carta: 'Carta', CartaLink: 'Carta con link Stripe', Bonifico: 'Bonifico', Generato: 'Generato', Inviato: 'Inviato', Firmato: 'Firmato', Rifiutato: 'Rifiutato',
}
export const etichetta = (v: string | null | undefined) => (v && etichettePagamento[v]) || v || '—'
