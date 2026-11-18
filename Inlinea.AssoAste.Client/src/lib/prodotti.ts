import type { Prodotto, ProdottoInput } from '@/api'

/** Errore da mostrare nel form prodotto, o undefined se valido. Blocca anche i NaN degli input numerici vuoti: non arrivano al Backend. */
export function validaProdotto(v: ProdottoInput): string | undefined {
  if (!v.nome.trim()) return 'Il nome è obbligatorio.'
  if (!Number.isFinite(v.prezzo) || v.prezzo < 0) return 'Il prezzo deve essere un numero maggiore o uguale a zero.'
  if (!Number.isFinite(v.aliquotaIva) || v.aliquotaIva < 0 || v.aliquotaIva > 100) return "L'aliquota IVA deve essere tra 0 e 100."
  if (v.componenti.some(c => !c.prodottoId)) return 'Scegli il prodotto di ogni componente, o togli le righe vuote.'
  if (v.componenti.some(c => !Number.isInteger(c.quantita) || c.quantita < 1)) return 'La quantità di ogni componente deve essere un intero maggiore di zero.'
  return undefined
}

/** Bundle: valore dei componenti a prezzo pieno, confrontato con il prezzo del bundle (che resta il suo Prezzo). */
export function valoreComponenti(c: { prodottoId: string; quantita: number }[], perId: Map<string, Prodotto>) {
  return c.reduce((s, x) => s + (perId.get(x.prodottoId)?.prezzo ?? 0) * (Number.isFinite(x.quantita) ? x.quantita : 0), 0)
}
