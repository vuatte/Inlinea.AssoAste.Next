import type { ReactNode } from 'react'
import { Card, CardAction, CardContent, CardHeader, CardTitle } from '@/components/ui/card'

/** Card con elenco etichetta/valore (equivalente di el-card + el-descriptions). `azione` va in alto a destra. */
export function Scheda({ titolo, azione, children }: { titolo: string; azione?: ReactNode; children: ReactNode }) {
  return (
    <Card>
      <CardHeader><CardTitle>{titolo}</CardTitle>{azione && <CardAction>{azione}</CardAction>}</CardHeader>
      <CardContent><dl className="grid grid-cols-[10rem_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">{children}</dl></CardContent>
    </Card>
  )
}

export function Campo({ label, children }: { label: string; children: ReactNode }) {
  return <><dt className="text-muted-foreground">{label}</dt><dd className="wrap-anywhere">{children}</dd></>
}
