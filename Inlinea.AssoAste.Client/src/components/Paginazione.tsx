import type { ReactNode } from 'react'
import { ChevronLeft, ChevronRight } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'

/** Paginazione lato server: righe per pagina, "Pagina x di y", precedente/successiva. `riepilogo` va a sinistra (es. "649 richieste"). */
export function Paginazione({ totale, pagina, perPagina, dimensioni, onPagina, onPerPagina, riepilogo }: {
  totale: number
  pagina: number
  perPagina: number
  dimensioni: number[]
  onPagina: (pagina: number) => void
  onPerPagina: (perPagina: number) => void
  riepilogo?: ReactNode
}) {
  const pagine = Math.max(1, Math.ceil(totale / perPagina))
  return (
    <div className="flex flex-wrap items-center justify-end gap-3 text-sm">
      {riepilogo && <span className="mr-auto text-muted-foreground">{riepilogo}</span>}
      <Select items={dimensioni.map(n => ({ value: n, label: `${n} per pagina` }))} value={perPagina} onValueChange={v => v && onPerPagina(v)}>
        <SelectTrigger className="w-36" aria-label="Righe per pagina"><SelectValue /></SelectTrigger>
        <SelectContent>{dimensioni.map(n => <SelectItem key={n} value={n}>{n} per pagina</SelectItem>)}</SelectContent>
      </Select>
      <span>Pagina {pagina} di {pagine}</span>
      <Button variant="outline" size="icon" aria-label="Pagina precedente" disabled={pagina <= 1} onClick={() => onPagina(pagina - 1)}><ChevronLeft /></Button>
      <Button variant="outline" size="icon" aria-label="Pagina successiva" disabled={pagina >= pagine} onClick={() => onPagina(pagina + 1)}><ChevronRight /></Button>
    </div>
  )
}
