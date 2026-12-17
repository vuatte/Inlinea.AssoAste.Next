import { lazy, Suspense, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { LoaderCircle } from 'lucide-react'
import { toast } from 'sonner'
import { api } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'

const EditorEmail = lazy(() => import('@/components/email/EditorEmail').then(m => ({ default: m.EditorEmail })))

interface Proposta {
  oggetto: string
  corpo: string
  attivo: boolean
  destinatari: { id: string; nome: string; email: string; preselezionato: boolean }[]
}

/** Notifica a mano ai colleghi dello staff: proposta (oggetto, testo, destinatari) dal Backend, modificabile prima dell'invio. */
export function NotificaStaff({ id, aperto, onChiudi }: { id: string; aperto: boolean; onChiudi: () => void }) {
  // gcTime 0: a ogni apertura si riparte dalla proposta del Backend, senza cache fra un'apertura e l'altra.
  const proposta = useQuery({
    queryKey: ['richiesta', id, 'notifica-staff'],
    queryFn: () => api<Proposta>(`/incidenti/${id}/notifica-staff`),
    enabled: aperto,
    gcTime: 0,
  })

  return (
    <Dialog open={aperto} onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-4xl">
        <DialogHeader>
          <DialogTitle>Notifica allo staff</DialogTitle>
          <DialogDescription>Scrivi ai colleghi che seguono questa richiesta: l'email parte da AssoAste e resta registrata in timeline.</DialogDescription>
        </DialogHeader>
        {proposta.isError && <Alert variant="destructive"><AlertDescription>{proposta.error.message}</AlertDescription></Alert>}
        {proposta.data
          ? <Form id={id} p={proposta.data} onChiudi={onChiudi} />
          : !proposta.isError && <LoaderCircle className="mx-auto size-5 animate-spin text-muted-foreground" aria-label="Caricamento" />}
      </DialogContent>
    </Dialog>
  )
}

// Montato solo a proposta caricata: gli stati iniziali vengono dalla proposta.
function Form({ id, p, onChiudi }: { id: string; p: Proposta; onChiudi: () => void }) {
  const queryClient = useQueryClient()
  const [selezionati, setSelezionati] = useState(() => p.destinatari.filter(d => d.preselezionato).map(d => d.id))
  const [oggetto, setOggetto] = useState(p.oggetto)
  const [corpo, setCorpo] = useState(p.corpo)

  const invia = useMutation({
    mutationFn: () => api<{ destinatari: string[] }>(`/incidenti/${id}/notifica-staff`, {
      method: 'POST',
      body: JSON.stringify({ destinatariIds: selezionati, oggetto, corpo }),
    }),
    onSuccess: async r => {
      toast.success(`Notifica inviata a ${r.destinatari.join(', ')}`)
      await queryClient.invalidateQueries({ queryKey: ['richiesta', id, 'timeline'] })
      onChiudi()
    },
  })

  return (
    <>
      {!p.attivo && (
        <Alert variant="destructive">
          <AlertDescription className="text-inherit">Il modello «Notifica allo staff» è disattivato in Configurazione → Modelli email.</AlertDescription>
        </Alert>
      )}
      <div className="space-y-2">
        {p.destinatari.length === 0 && <p className="text-sm text-muted-foreground">Nessun destinatario disponibile.</p>}
        {p.destinatari.map(d => (
          <label key={d.id} className="flex items-center gap-2 text-sm">
            <Checkbox checked={selezionati.includes(d.id)} onCheckedChange={on => setSelezionati(on ? [...selezionati, d.id] : selezionati.filter(x => x !== d.id))} />
            {d.nome} — {d.email}
          </label>
        ))}
      </div>
      <Input maxLength={500} value={oggetto} onChange={e => setOggetto(e.target.value)} aria-label="Oggetto" placeholder="Oggetto" />
      <Suspense fallback={<LoaderCircle className="mx-auto size-5 animate-spin text-muted-foreground" aria-label="Caricamento" />}>
        <div className="max-h-[50vh] min-w-0 overflow-y-auto"><EditorEmail value={corpo} onChange={setCorpo} campi={[]} /></div>
      </Suspense>
      {invia.error && <Alert variant="destructive"><AlertDescription>{invia.error.message}</AlertDescription></Alert>}
      <DialogFooter>
        <Button variant="outline" onClick={onChiudi}>Annulla</Button>
        <Button disabled={!p.attivo || invia.isPending || selezionati.length === 0 || !oggetto.trim()} onClick={() => invia.mutate()}>
          {invia.isPending && <LoaderCircle className="animate-spin" />}Invia
        </Button>
      </DialogFooter>
    </>
  )
}
