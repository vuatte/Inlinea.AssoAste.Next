import { useState, type ComponentProps } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getRouteApi, Link, useCanGoBack, useRouter } from '@tanstack/react-router'
import { useForm } from '@tanstack/react-form'
import { ArrowLeft, List, LoaderCircle, Plus } from 'lucide-react'
import { toast } from 'sonner'
import { api, etichetta, type ClienteInput, type SchedaCliente } from '@/api'
import { Campo, Scheda } from '@/components/Scheda'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { usePermessi } from '@/lib/auth'
import { SchedaUtenteSheet } from '@/views/clienti/UtentiRicercheView'
import { data } from '@/lib/formato'

const route = getRouteApi('/clienti/$id')

const val = (v: string | null | undefined) => v || '—'

// Campi del form (tipoCliente non è modificabile qui: codice CRM senza etichette, viene rimandato invariato).
const campi: [Exclude<keyof ClienteInput, 'attivo' | 'tipoCliente'>, string][] = [
  ['cognome', 'Cognome'], ['nome', 'Nome'], ['ragioneSociale', 'Ragione sociale'], ['codiceFiscale', 'Codice fiscale'],
  ['partitaIva', 'Partita IVA'], ['codiceSdi', 'Codice SDI'], ['email', 'E-mail'], ['pec', 'PEC'], ['cellulare', 'Cellulare'],
  ['telefono', 'Telefono'], ['indirizzo', 'Indirizzo'], ['comune', 'Comune'], ['cap', 'CAP'], ['provincia', 'Provincia'],
]

export function ClienteView() {
  const { id } = route.useParams()
  const router = useRouter()
  const canGoBack = useCanGoBack()
  const can = usePermessi()
  const [modifica, setModifica] = useState(false)
  const [ricerche, setRicerche] = useState<ComponentProps<typeof SchedaUtenteSheet>['selezionato']>(null)
  const scheda = useQuery({ queryKey: ['cliente', id], queryFn: () => api<SchedaCliente>(`/api/clienti/${id}`) })

  const indietro = () => (canGoBack ? router.history.back() : router.navigate({ to: '/' }))

  if (scheda.isPending) return <LoaderCircle className="mx-auto mt-16 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />
  const s = scheda.data
  const c = s?.contatto
  const nominativo = c ? [c.cognome, c.nome, c.ragioneSociale].filter(Boolean).join(' ') || 'Cliente' : ''
  const indirizzo = c ? [c.indirizzo, [c.cap, c.comune, c.provincia && `(${c.provincia})`].filter(Boolean).join(' ')].filter(Boolean).join(', ') : ''

  return (
    <div className="max-w-350 space-y-4">
      <Button variant="ghost" onClick={indietro}><ArrowLeft />Indietro</Button>
      {scheda.isError && <Alert variant="destructive"><AlertDescription>{scheda.error.message}</AlertDescription></Alert>}

      {s && c && (
        <>
          <div className="flex flex-wrap items-center justify-between gap-4">
            <h1 className="flex flex-wrap items-center gap-2 text-2xl font-semibold">
              {nominativo}
              {!c.attivo && <Badge variant="secondary">Disattivato</Badge>}
              {c.daCrm && <Badge variant="outline">Importato dal CRM</Badge>}
            </h1>
            <div className="flex flex-wrap gap-2">
              {can('ricerche.visualizza') && s.areaPersonale.idAnagrafica != null && (
                <Button variant="outline" onClick={() => setRicerche({ utente: { idAnagrafica: s.areaPersonale.idAnagrafica!, nome: c.nome, cognome: c.cognome, email: c.email }, tab: 'ricerche' })}>
                  <List />Ricerche salvate
                </Button>
              )}
              {/* senza email la richiesta non si può creare (serve per la conferma al cliente): prima si aggiunge con "Modifica" */}
              {can('richieste.gestisci') && (
                c.email
                  ? <Button variant="outline" nativeButton={false} render={<Link to="/richieste/nuova" search={{ cliente: id }} />}><Plus />Nuova richiesta</Button>
                  : <Button variant="outline" disabled title="Aggiungi prima l'e-mail del cliente"><Plus />Nuova richiesta</Button>
              )}
              {can('clienti.modifica') && !modifica && <Button onClick={() => setModifica(true)}>Modifica</Button>}
            </div>
          </div>

          <div className="grid items-start gap-4 min-[1100px]:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
            {modifica
              ? <FormAnagrafica id={id} contatto={c} onChiudi={() => setModifica(false)} />
              : (
                <Scheda titolo="Anagrafica">
                  <Campo label="Cognome">{val(c.cognome)}</Campo>
                  <Campo label="Nome">{val(c.nome)}</Campo>
                  <Campo label="Ragione sociale">{val(c.ragioneSociale)}</Campo>
                  <Campo label="Codice fiscale">{val(c.codiceFiscale)}</Campo>
                  <Campo label="Partita IVA">{val(c.partitaIva)}</Campo>
                  <Campo label="Codice SDI">{val(c.codiceSdi)}</Campo>
                  <Campo label="E-mail">{c.email ? <a className="underline" href={`mailto:${c.email}`}>{c.email}</a> : '—'}</Campo>
                  <Campo label="PEC">{c.pec ? <a className="underline" href={`mailto:${c.pec}`}>{c.pec}</a> : '—'}</Campo>
                  <Campo label="Cellulare">{c.cellulare ? <a className="underline" href={`tel:${c.cellulare}`}>{c.cellulare}</a> : '—'}</Campo>
                  <Campo label="Telefono">{c.telefono ? <a className="underline" href={`tel:${c.telefono}`}>{c.telefono}</a> : '—'}</Campo>
                  <Campo label="Indirizzo">{val(indirizzo)}</Campo>
                </Scheda>
              )}

            {!s.areaPersonale.disponibile || !s.areaPersonale.presente
              ? (
                <Card>
                  <CardHeader><CardTitle>Area personale</CardTitle></CardHeader>
                  <CardContent className="py-6 text-center text-muted-foreground">
                    {s.areaPersonale.disponibile ? "Nessun accesso all'area personale." : 'Informazioni non disponibili.'}
                  </CardContent>
                </Card>
              )
              : (
                <Scheda titolo="Area personale">
                  <Campo label="Username">{val(s.areaPersonale.username)}</Campo>
                  <Campo label="Stato">
                    <Badge variant={s.areaPersonale.attivo ? 'default' : 'secondary'}>{s.areaPersonale.attivo ? 'Attivo' : 'Non attivo'}</Badge>
                  </Campo>
                  <Campo label="Creato il">{data(s.areaPersonale.dataCreazione)}</Campo>
                </Scheda>
              )}
          </div>

          <Card>
            <CardHeader><CardTitle>Richieste ({s.richieste.length})</CardTitle></CardHeader>
            <CardContent>
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Numero</TableHead><TableHead>Titolo</TableHead><TableHead>Stato</TableHead>
                    <TableHead>Contratto</TableHead><TableHead>Pagamento</TableHead><TableHead>Creata il</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {s.richieste.length === 0 && <TableRow><TableCell colSpan={6} className="h-16 text-center text-muted-foreground">Nessuna richiesta.</TableCell></TableRow>}
                  {s.richieste.map(r => (
                    <TableRow key={r.id} className="cursor-pointer" onClick={() => router.navigate({ to: '/richieste/$id', params: { id: r.id } })}>
                      {/* il link rende la riga raggiungibile da tastiera */}
                      <TableCell><Link to="/richieste/$id" params={{ id: r.id }} className="font-medium whitespace-nowrap hover:underline" onClick={e => e.stopPropagation()}>{r.ticket}</Link></TableCell>
                      <TableCell className="whitespace-normal">{val(r.titolo)}</TableCell>
                      <TableCell className="whitespace-normal">{r.stato}</TableCell>
                      <TableCell>{etichetta(r.contratto)}</TableCell>
                      <TableCell>{etichetta(r.pagamento)}</TableCell>
                      <TableCell>{data(r.creatoIl)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        </>
      )}
      <SchedaUtenteSheet selezionato={ricerche} onChiudi={() => setRicerche(null)} onTab={tab => setRicerche(r => r && { ...r, tab })} />
    </div>
  )
}

function FormAnagrafica({ id, contatto, onChiudi }: { id: string; contatto: SchedaCliente['contatto']; onChiudi: () => void }) {
  const queryClient = useQueryClient()
  const salva = useMutation({
    mutationFn: (dati: ClienteInput) => api<SchedaCliente>(`/api/clienti/${id}`, { method: 'PUT', body: JSON.stringify(dati) }),
    onSuccess: s => {
      queryClient.setQueryData(['cliente', id], s)
      toast.success('Dati salvati')
      onChiudi()
    },
  })
  // Solo i campi modificabili: id e daCrm non vanno nel PUT.
  const { id: _id, daCrm: _daCrm, ...iniziali } = contatto
  const form = useForm({ defaultValues: iniziali as ClienteInput, onSubmit: ({ value }) => salva.mutateAsync(value).catch(() => {}) })

  return (
    <Card>
      <CardHeader><CardTitle>Anagrafica</CardTitle></CardHeader>
      <CardContent>
        <form className="space-y-4" onSubmit={e => { e.preventDefault(); void form.handleSubmit() }}>
          {salva.isError && <Alert variant="destructive"><AlertDescription>{salva.error.message}</AlertDescription></Alert>}
          <div className="grid grid-cols-[repeat(auto-fill,minmax(14rem,1fr))] gap-x-4 gap-y-3">
            {campi.map(([k, etichetta]) => (
              <form.Field key={k} name={k}>
                {f => (
                  <div className="space-y-1.5">
                    <Label htmlFor={`cliente-${k}`}>{etichetta}</Label>
                    <Input id={`cliente-${k}`} value={f.state.value ?? ''} onBlur={f.handleBlur} onChange={e => f.handleChange(e.target.value || null)} />
                  </div>
                )}
              </form.Field>
            ))}
          </div>
          <form.Field name="attivo">
            {f => (
              <Label className="font-normal">
                <Checkbox checked={f.state.value} onCheckedChange={v => f.handleChange(v)} />Attivo
              </Label>
            )}
          </form.Field>
          <div className="flex justify-end gap-2">
            <Button type="button" variant="outline" disabled={salva.isPending} onClick={onChiudi}>Annulla</Button>
            <Button type="submit" disabled={salva.isPending}>{salva.isPending && <LoaderCircle className="animate-spin" />}Salva</Button>
          </div>
        </form>
      </CardContent>
    </Card>
  )
}
