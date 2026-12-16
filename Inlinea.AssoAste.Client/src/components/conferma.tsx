import { useEffect, useState } from 'react'
import { TriangleAlert } from 'lucide-react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent, AlertDialogDescription,
  AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from '@/components/ui/alert-dialog'

/** avviso: testo in un riquadro ambra sotto la domanda (conseguenze da sapere prima di confermare). */
type Opzioni = { titolo: string; testo: string; conferma?: string; pericolosa?: boolean; avviso?: string | null }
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
        {r?.avviso && (
          <Alert className="border-amber-500/50 bg-amber-50 text-amber-900 dark:bg-amber-950/40 dark:text-amber-200">
            <TriangleAlert />
            <AlertDescription className="text-current">{r.avviso}</AlertDescription>
          </Alert>
        )}
        <AlertDialogFooter>
          <AlertDialogCancel onClick={() => chiudi(false)}>Annulla</AlertDialogCancel>
          <AlertDialogAction variant={r?.pericolosa ? 'destructive' : 'default'} onClick={() => chiudi(true)}>{r?.conferma ?? 'Conferma'}</AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  )
}
