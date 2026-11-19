// Ciclo di ordinamento delle intestazioni di colonna (lato server): `sort` è il valore nell'URL ("campo" o "-campo"),
// `predefinito` quello che il Backend usa quando manca.

export type Verso = 'asc' | 'desc' | null

export function versoOrdinamento(campo: string, sort: string | undefined, predefinito: string): Verso {
  const attuale = sort ?? predefinito
  return attuale === campo ? 'asc' : attuale === `-${campo}` ? 'desc' : null
}

/**
 * Ciclo come el-table: crescente → decrescente → predefinito (undefined).
 * Sulla colonna del predefinito il verso predefinito conta già come un passo, così ogni clic cambia l'ordine.
 */
export function prossimoOrdinamento(campo: string, sort: string | undefined, predefinito: string): string | undefined {
  const verso = versoOrdinamento(campo, sort, predefinito)
  if (verso === null) return campo
  if (verso === 'asc') return `-${campo}` === predefinito ? undefined : `-${campo}`
  return sort === undefined ? campo : undefined
}
