import { api, apiBlob } from '@/api'
import type { CampoEmail } from '@/lib/modelliEmail'

// Modello del contratto (Backend: ContrattoEndpoints). Stessi segnaposto {{…}} e stesso editor dei modelli email; esce in PDF.
export interface TestoContratto { corpo: string; campi: CampoEmail[]; modificato: boolean; modificatoIl: string | null; modificatoDa: string | null }

const base = '/api/modello-contratto'
export const leggiModelloContratto = () => api<TestoContratto>(base)
export const salvaModelloContratto = (corpo: string) => api<void>(base, { method: 'PUT', body: JSON.stringify({ corpo }) })
export const ripristinaModelloContratto = () => api<void>(`${base}/ripristina`, { method: 'POST' })
export const anteprimaModelloContratto = (corpo: string, incidentId: string | null) => apiBlob(`${base}/anteprima`, { corpo, incidentId })

/** Testo del modello da cui partire per modificarlo solo per una richiesta. */
export const testoContrattoRichiesta = (id: string) => api<TestoContratto>(`/incidenti/${id}/contratto/testo`)
export const anteprimaContrattoRichiesta = (id: string, corpo?: string) =>
  corpo === undefined ? apiBlob(`/incidenti/${id}/contratto/anteprima`) : apiBlob(`/incidenti/${id}/contratto/anteprima`, { corpo })

/** Apre il PDF in una nuova scheda; se il browser blocca la finestra, lo scarica. */
export function apriPdf(pdf: Blob, nomeFile: string) {
  const url = URL.createObjectURL(pdf)
  if (!window.open(url, '_blank')) Object.assign(document.createElement('a'), { href: url, download: nomeFile }).click()
  // Revocare subito annullerebbe apertura/download: si lascia al browser il tempo di leggere il blob.
  setTimeout(() => URL.revokeObjectURL(url), 60000)
}
