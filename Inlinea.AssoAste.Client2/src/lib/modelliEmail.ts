// Modelli email (Backend: Features/Email, permesso email.modelli.gestisci). Enum come stringhe, JSON camelCase.
import { api, apiBlob, apiForm } from '@/api'

export type TipoCampo = 'Testo' | 'Link' | 'Blocco' | 'Indirizzo'
export type AreaEmail = 'Sito' | 'Richieste' | 'Firma'

export interface ModelloEmailRiga {
  codice: string; nome: string; descrizione: string; area: AreaEmail; attivo: boolean
  modificatoIl: string | null; modificatoDa: string | null; modificato: boolean
}
export interface CampoEmail { chiave: string; etichetta: string; tipo: TipoCampo; esempio: string; obbligatorio: boolean }
export interface AllegatoModello { id: string; nomeFile: string; mime: string | null; dimensione: number; caricatoIl: string }
export interface TestoEmail {
  mittenteIndirizzo: string; mittenteNome: string | null; rispondiA: string | null
  a: string; cc: string | null; ccn: string | null; ccnGenerale: boolean; unaPerDestinatario: boolean
  oggetto: string; corpo: string
}
export interface ModelloEmailDettaglio {
  codice: string; nome: string; descrizione: string; area: AreaEmail; impaginazione: string
  campi: CampoEmail[]; testo: TestoEmail; attivo: boolean; allegati: AllegatoModello[]
  modificatoIl: string | null; modificatoDa: string | null
}
export interface Anteprima { oggetto: string; html: string; a: string[]; cc: string[]; ccn: string[]; testo: string }
export interface EsitoInvio { inviata: boolean; avviso: string | null; destinatari: string[] }

const base = '/api/modelli-email'
const enc = encodeURIComponent

export const elencoModelli = () => api<ModelloEmailRiga[]>(base)
export const dettaglioModello = (codice: string) => api<ModelloEmailDettaglio>(`${base}/${enc(codice)}`)
export const salvaModello = (codice: string, testo: TestoEmail, attivo: boolean) =>
  api<{ id: string | null }>(`${base}/${enc(codice)}`, { method: 'PUT', body: JSON.stringify({ testo, attivo }) })
export const ripristinaModello = (codice: string) => api<{ id: string | null }>(`${base}/${enc(codice)}/ripristina`, { method: 'POST' })
export const anteprimaModello = (codice: string, testo: TestoEmail | null, incidentId: string | null) =>
  api<Anteprima>(`${base}/${enc(codice)}/anteprima`, { method: 'POST', body: JSON.stringify({ testo, incidentId }) })
export const provaModello = (codice: string, testo: TestoEmail | null, incidentId: string | null, indirizzo: string) =>
  api<EsitoInvio>(`${base}/${enc(codice)}/prova`, { method: 'POST', body: JSON.stringify({ testo, incidentId, indirizzo }) })
export function caricaAllegato(codice: string, file: File) {
  const f = new FormData()
  f.append('file', file)
  return apiForm<{ id: string }>(`${base}/${enc(codice)}/allegati`, f)
}
export const eliminaAllegato = (codice: string, id: string) =>
  api<{ id: string | null }>(`${base}/${enc(codice)}/allegati/${id}`, { method: 'DELETE' })
export const scaricaAllegato = (codice: string, id: string) => apiBlob(`${base}/${enc(codice)}/allegati/${id}`)

/** Testo salvato `{{X}}` → span che l'editor trasforma in etichetta. Solo nel testo: gli attributi (es. href) restano invariati. */
export const daModello = (html: string) =>
  html.replace(/(<[^>]*>)|\{\{([A-Za-z0-9_.]+)\}\}/g, (_m, tag: string | undefined, k: string) => tag ?? `<span data-campo="${k}"></span>`)

/** HTML dell'editor → testo salvato: le etichette tornano `{{X}}`. */
export const aModello = (html: string) => html.replace(/<span data-campo="([A-Za-z0-9_.]+)"[^>]*>.*?<\/span>/g, '{{$1}}')

export const MAX_ALLEGATO = 10 * 1024 * 1024
