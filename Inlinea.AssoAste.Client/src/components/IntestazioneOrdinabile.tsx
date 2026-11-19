import { ArrowDown, ArrowUp, ArrowUpDown } from 'lucide-react'
import { prossimoOrdinamento, versoOrdinamento } from '@/lib/ordinamento'
import { cn } from '@/lib/utils'

/**
 * Intestazione di colonna ordinabile lato server. `sort` è il valore nell'URL ("campo" o "-campo"), `predefinito` quello del Backend
 * quando non c'è. Ciclo in lib/ordinamento.
 */
export function IntestazioneOrdinabile({ campo, etichetta, sort, predefinito, onSort }: {
  campo: string
  etichetta: string
  sort: string | undefined
  predefinito: string
  onSort: (sort: string | undefined) => void
}) {
  const verso = versoOrdinamento(campo, sort, predefinito)
  const Icona = verso === 'asc' ? ArrowUp : verso === 'desc' ? ArrowDown : ArrowUpDown
  return (
    <button type="button" className="inline-flex items-center gap-1 hover:text-foreground" onClick={() => onSort(prossimoOrdinamento(campo, sort, predefinito))}>
      {etichetta}<Icona className={cn('size-3.5', !verso && 'opacity-40')} aria-hidden />
      {/* aria-sort vale solo sulle intestazioni di tabella, non sul pulsante: il verso si annuncia come testo */}
      {verso && <span className="sr-only">{verso === 'asc' ? ', ordinata in modo crescente' : ', ordinata in modo decrescente'}</span>}
    </button>
  )
}
