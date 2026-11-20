// Colori dei badge di stato e di esito, unici per elenco, dettaglio e (poi) cruscotto. Leggibili anche col tema scuro.

const AMBRA = 'bg-amber-100 text-amber-900 dark:bg-amber-500/15 dark:text-amber-300'
const BLU = 'bg-blue-100 text-blue-900 dark:bg-blue-500/15 dark:text-blue-300'
const VIOLA = 'bg-violet-100 text-violet-900 dark:bg-violet-500/15 dark:text-violet-300'
const VERDE = 'bg-emerald-100 text-emerald-900 dark:bg-emerald-500/15 dark:text-emerald-300'
const ARANCIO = 'bg-orange-100 text-orange-900 dark:bg-orange-500/15 dark:text-orange-300'
const GRIGIO ='bg-muted text-muted-foreground'
const ROSSO = 'bg-red-100 text-red-900 dark:bg-red-500/15 dark:text-red-300'

/** Fase della pipeline (StatoIncident.Id del Backend): attesa = ambra, dati = blu, lavorazione = viola, completata = verde, annullata = grigio. */
export function classiStato(statoId: number) {
  return ({ 1: AMBRA, 2: AMBRA, 3: BLU, 4: VIOLA, 5: VIOLA, 6: VERDE, 7: GRIGIO } as Record<number, string>)[statoId] ?? GRIGIO
}

/** Tipo di attività in timeline (TipoAttivita del Backend): email = arancio, nota = ambra, telefonata = verde, cambio stato = viola, sistema = grigio. */
export function classiTipoAttivita(tipo: string) {
  return ({ Email: ARANCIO, Nota: AMBRA, Telefonata: VERDE, CambioStato: VIOLA } as Record<string, string>)[tipo] ?? GRIGIO
}

/** Contratto/pagamento: fatto = verde, in attesa = ambra, rifiutato = rosso, altro/assente = neutro. */
export function classiEsito(valore: string | null | undefined) {
  if (valore === 'Firmato' || valore === 'Pagato') return VERDE
  if (valore === 'DaPagare' || valore === 'Inviato' || valore === 'Generato' || valore === 'ContabileDaVerificare') return AMBRA
  if (valore === 'Rifiutato' || valore === 'ContabileRespinta') return ROSSO
  return GRIGIO
}
