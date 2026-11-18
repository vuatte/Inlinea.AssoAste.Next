import type { ReactNode } from 'react'

/** Schermata centrata con titolo, spiegazione e azioni (equivalente di el-result). */
export function Messaggio({ titolo, testo, children }: { titolo: string; testo: string; children?: ReactNode }) {
  return (
    <div className="flex min-h-[50vh] flex-col items-center justify-center gap-3 p-6 text-center">
      <h1 className="text-xl font-semibold">{titolo}</h1>
      <p className="max-w-md text-muted-foreground">{testo}</p>
      {children && <div className="mt-2 flex gap-2">{children}</div>}
    </div>
  )
}
