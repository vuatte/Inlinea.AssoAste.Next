// Formattazioni italiane condivise dalle viste. Valore mancante → '—'.
const VUOTO = '—'
const formatoEuro = new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' })

/** 18/11/2026 */
export const data = (s: string | null | undefined) => (s ? new Date(s).toLocaleDateString('it-IT') : VUOTO)
/** 18/11/2026, 13:50:07 */
export const dataOra = (s: string | null | undefined) => (s ? new Date(s).toLocaleString('it-IT') : VUOTO)
/** 1.234,50 € */
export const euro = (n: number | null | undefined) => (n === null || n === undefined || Number.isNaN(n) ? VUOTO : formatoEuro.format(n))
const relativa = new Intl.RelativeTimeFormat('it', { numeric: 'auto' })
const UNITA: [Intl.RelativeTimeFormatUnit, number][] = [['year', 365 * 86400], ['month', 30 * 86400], ['day', 86400], ['hour', 3600], ['minute', 60]]
/** "2 mesi fa", "ieri", "3 ore fa": la prima unità che ci sta almeno una volta, arrotondata. */
export function dataRelativa(s: string | null | undefined, ora = new Date()) {
  if (!s) return VUOTO
  const secondi = (new Date(s).getTime() - ora.getTime()) / 1000
  const [unita, durata] = UNITA.find(([, d]) => Math.abs(secondi) >= d) ?? ['second', 1]
  return relativa.format(Math.round(secondi / durata), unita)
}
/** Testo o '—' se vuoto. */
export const val = (s: string | null | undefined) => s || VUOTO
