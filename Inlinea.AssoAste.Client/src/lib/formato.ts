// Formattazioni italiane condivise dalle viste. Valore mancante → '—'.
const VUOTO = '—'
const formatoEuro = new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' })

/** 18/11/2026 */
export const data = (s: string | null | undefined) => (s ? new Date(s).toLocaleDateString('it-IT') : VUOTO)
/** 18/11/2026, 13:50:07 */
export const dataOra = (s: string | null | undefined) => (s ? new Date(s).toLocaleString('it-IT') : VUOTO)
/** 1.234,50 € */
export const euro = (n: number | null | undefined) => (n === null || n === undefined || Number.isNaN(n) ? VUOTO : formatoEuro.format(n))
/** Testo o '—' se vuoto. */
export const val = (s: string | null | undefined) => s || VUOTO
