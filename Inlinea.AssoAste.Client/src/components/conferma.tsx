import { useEffect, useState } from 'react'
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent, AlertDialogDescription,
  AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog'

type Opzioni = { titolo: string; testo: string; conferma?: string; pericolosa?: boolean }
type Richiesta = Opzioni & { risolvi: (ok: boolean) => void }

let mostra: ((r: Richiesta) => void) | null = null

/** Equivalente di ElMessageBox.confirm: `if (!(await conferma({ titolo, testo }))) return`. Richiede <ConfermaHost /> montato una volta (main.tsx). */
// eslint-disable-next-line react/only-export-components -- la funzione deve stare accanto al suo host; costa solo il fast refresh di questo file
export function conferma(opzioni: Opzioni): Promise<boolean> {
  return new Promise(risolvi => (mostra ? mostra({ ...opzioni, risolvi }) : risolvi(window.confirm(opzioni.testo))))
}

export function ConfermaHost() {
  const [r, setR] = useState<Richiesta | null>(null)
  useEffect(() => {
    mostra = setR
    return () => { mostra = null }
  }, [])
  const chiudi = (ok: boolean) => {
    r?.risolvi(ok)
    setR(null)
  }
  return (
    <AlertDialog open={!!r} onOpenChange={o => !o && chiudi(false)}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{r?.titolo}</AlertDialogTitle>
          <AlertDialogDescription>{r?.testo}</AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel onClick={() => chiudi(false)}>Annulla</AlertDialogCancel>
          <AlertDialogAction variant={r?.pericolosa ? 'destructive' : 'default'} onClick={() => chiudi(true)}>{r?.conferma ?? 'Conferma'}</AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  )
}
