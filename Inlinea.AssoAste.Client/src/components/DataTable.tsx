import type { ReactNode } from 'react'
import type { ReactTable, RowData, TableFeatures } from '@tanstack/react-table'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { cn } from '@/lib/utils'

type Props<TF extends TableFeatures, TD extends RowData> = {
  table: ReactTable<TF, TD>
  /** Primo caricamento: righe scheletro al posto dei dati. */
  caricamento: boolean
  /** Testo della riga quando non ci sono dati (es. "Nessun prodotto."). */
  vuoto: string
  righeScheletro?: number
  /** Dati vecchi mostrati mentre arrivano i nuovi (keepPreviousData): tabella attenuata. */
  inAggiornamento?: boolean
  /** Click sulla riga: scorciatoia, l'azione deve restare raggiungibile da tastiera con un link o un pulsante nella riga. */
  onRiga?: (riga: TD) => void
  /** Ultima cella della riga (pulsanti), con intestazione nascosta "Azioni". */
  azioni?: (riga: TD) => ReactNode
  className?: string
}

/** Tabella TanStack Table v9 con lo stile shadcn: intestazioni, scheletro, riga vuota, righe cliccabili. Le celle vanno a capo. */
export function DataTable<TF extends TableFeatures, TD extends RowData>({
  table, caricamento, vuoto, righeScheletro = 6, inAggiornamento, onRiga, azioni, className,
}: Props<TF, TD>) {
  const gruppi = table.getHeaderGroups()
  const colonne = (gruppi[0]?.headers.length ?? 1) + (azioni ? 1 : 0)
  const righe = table.getRowModel().rows

  return (
    <div className={cn('transition-opacity', inAggiornamento && 'opacity-60', className)}>
      <Table>
        <TableHeader>
          {gruppi.map(g => (
            <TableRow key={g.id}>
              {g.headers.map(h => <TableHead key={h.id}>{h.isPlaceholder ? null : <table.FlexRender header={h} />}</TableHead>)}
              {azioni && <TableHead><span className="sr-only">Azioni</span></TableHead>}
            </TableRow>
          ))}
        </TableHeader>
        <TableBody>
          {caricamento
            ? Array.from({ length: righeScheletro }, (_, i) => (
              <TableRow key={i}><TableCell colSpan={colonne}><Skeleton className="h-5 w-full" /></TableCell></TableRow>
            ))
            : righe.length === 0
              ? <TableRow><TableCell colSpan={colonne} className="h-24 text-center text-muted-foreground">{vuoto}</TableCell></TableRow>
              : righe.map(r => (
                <TableRow key={r.id} className={onRiga && 'cursor-pointer'} onClick={onRiga && (() => onRiga(r.original))}>
                  {r.getAllCells().map(c => <TableCell key={c.id} className="whitespace-normal"><table.FlexRender cell={c} /></TableCell>)}
                  {azioni && <TableCell className="text-right" onClick={e => e.stopPropagation()}>{azioni(r.original)}</TableCell>}
                </TableRow>
              ))}
        </TableBody>
      </Table>
    </div>
  )
}
