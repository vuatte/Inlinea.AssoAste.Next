import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getRouteApi, Link } from '@tanstack/react-router'
import { ArrowLeft, LoaderCircle } from 'lucide-react'
import { api, etichetta, type Attivita, type Dettaglio, type Stato } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Textarea } from '@/components/ui/textarea'
import { cn } from '@/lib/utils'
import { meQuery, usePermessi } from '@/lib/auth'
import { dataOra, euro, val } from '@/lib/formato'
import { classiStato } from '@/lib/stati'
import { Campo, Scheda } from '@/components/Scheda'

const route = getRouteApi('/richieste/$id')

// Etichette leggibili per gli eventi staff (i nomi tecnici sono quelli della tabella TransizioneStato).
const etichette: Record<string, string> = { LavorazioneIniziata: 'Inizia lavorazione', Completata: 'Segna come completata', Annullata: 'Annulla richiesta' }
// Colore in timeline per tipo di attività (TipoAttivita del Backend).
const coloreTipo: Record<string, string> = {
  Email: 'bg-blue-500', Nota: 'bg-amber-500', Telefonata: 'bg-emerald-500', CambioStato: 'bg-slate-400', Sistema: 'bg-slate-400',
}
const nomeTipo = (tipo: string) => (tipo === 'CambioStato' ? 'Cambio stato' : tipo)
const eHtml = (corpo: string | null) => !!corpo && /<[a-z!/]/i.test(corpo)

/** Corpo email/attività come testo semplice: niente HTML iniettato (contenuto esterno), si estrae il testo mantenendo gli a capo. */
function testo(corpo: string) {
  if (!eHtml(corpo)) return corpo.trim()
  const doc = new DOMParser().parseFromString(corpo.replace(/<br\s*\/?>|<\/(p|div|li|tr|h\d)>/gi, '$&\n'), 'text/html')
  doc.querySelectorAll('script, style, head').forEach(n => n.remove())
  return (doc.body.textContent ?? '').replace(/ /g, ' ').replace(/[ \t]+\n/g, '\n').replace(/\n{3,}/g, '\n\n').trim()
}
// L'iframe non eredita gli stili dell'app: font di base in testa, così gli stili dell'email prevalgono.
const conFontBase = (html: string) => `<style>body{margin:12px;font-family:system-ui,-apple-system,'Segoe UI',sans-serif;font-size:14px;line-height:1.5;color:#222}</style>${html}`

/** La pratica è già dell'utente corrente? Gli account di dominio non distinguono maiuscole e minuscole. */
const eMia = (assegnatoA: string | null, account: string | undefined) =>
  !!assegnatoA && !!account && assegnatoA.toUpperCase() === account.toUpperCase()

type AttivitaVista = Attivita & { testo: string }
const BLOCCO = 20

export function RichiestaView() {
  const { id } = route.useParams()
  const queryClient = useQueryClient()
  const can = usePermessi()
  const dettaglio = useQuery({ queryKey: ['richiesta', id], queryFn: () => api<Dettaglio>(`/incidenti/${id}`) })
  const timeline = useQuery({ queryKey: ['richiesta', id, 'timeline'], queryFn: () => api<Attivita[]>(`/incidenti/${id}/timeline`) })

  const me = useQuery(meQuery)

  // Scritture: dopo il successo si ricaricano scheda, timeline ed elenco (l'azione può aver cambiato stato e assegnatario);
  // gli errori (es. 409 transizione non ammessa) restano visibili sopra la scheda.
  const scrivi = useMutation({
    mutationFn: ({ path, body }: { path: string; body: unknown }) => api(path, { method: 'POST', body: JSON.stringify(body) }),
    onSuccess: () => Promise.all([
      queryClient.invalidateQueries({ queryKey: ['richiesta', id] }),
      queryClient.invalidateQueries({ queryKey: ['richieste'] }),
    ]),
  })

  const [nota, setNota] = useState('')
  const [visibili, setVisibili] = useState(BLOCCO)
  const [selezionata, setSelezionata] = useState<AttivitaVista | null>(null)
  const [forzaAperta, setForzaAperta] = useState(false)

  const d = dettaglio.data
  if (dettaglio.isPending) return <LoaderCircle className="mx-auto mt-16 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />

  const errore = dettaglio.error ?? timeline.error ?? scrivi.error
  const attivita = timeline.data ?? []
  const vista: AttivitaVista[] = attivita.slice(0, visibili).map(a => ({ ...a, testo: a.corpo ? testo(a.corpo) : '' }))
  const cliente = d ? [d.contatto.cognome, d.contatto.nome, d.contatto.ragioneSociale].filter(Boolean).join(' ') : ''

  async function aggiungiNota() {
    if (!nota.trim()) return
    await scrivi.mutateAsync({ path: `/incidenti/${id}/note`, body: { testo: nota } }).then(() => setNota(''), () => {})
  }

  return (
    <div className="max-w-350 space-y-4">
      <Button variant="ghost" nativeButton={false} render={<Link to="/" />}><ArrowLeft />Richieste</Button>
      {errore && <Alert variant="destructive"><AlertDescription>{errore.message}</AlertDescription></Alert>}

      {d && (
        <>
          <div className="flex flex-wrap items-start justify-between gap-4">
            <div>
              <h1 className="flex items-center gap-2 text-2xl font-semibold">
                {d.ticket}
                <span className={cn('rounded-full px-2.5 py-0.5 text-sm font-medium', classiStato(d.statoId))}>{d.stato}</span>
              </h1>
              <p className="text-muted-foreground">{d.titolo ?? 'Senza titolo'} · creata il {dataOra(d.creatoIl)}</p>
              <p className="text-sm">{d.assegnatoNome ? <>Assegnata a: <strong>{d.assegnatoNome}</strong></> : <span className="text-muted-foreground">Non assegnata</span>}</p>
            </div>
            <div className="flex flex-wrap gap-2">
              {!eMia(d.assegnatoA, me.data?.account) && (
                <Button variant="secondary" disabled={scrivi.isPending} onClick={() => scrivi.mutate({ path: `/incidenti/${id}/presa-in-carico`, body: {} })}>Prendo in carico</Button>
              )}
              {d.azioni.map(a => (
                <Button key={a} disabled={scrivi.isPending} onClick={() => scrivi.mutate({ path: `/incidenti/${id}/stato`, body: { evento: a } })}>{etichette[a] ?? a}</Button>
              ))}
              <Button variant="outline" disabled={scrivi.isPending} onClick={() => setForzaAperta(true)}>Forza stato…</Button>
            </div>
          </div>
          {d.descrizione && <p className="rounded-lg border bg-card px-4 py-3 whitespace-pre-wrap">{d.descrizione}</p>}

          <div className="grid items-start gap-4 min-[1100px]:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
            <div className="flex flex-col gap-4">
              <Scheda titolo="Cliente">
                <Campo label="Nominativo">{can('clienti.visualizza') ? <Link to="/clienti/$id" params={{ id: d.contatto.id }} className="underline">{val(cliente)}</Link> : val(cliente)}</Campo>
                <Campo label="Email">{d.contatto.email ? <a className="underline" href={`mailto:${d.contatto.email}`}>{d.contatto.email}</a> : '—'}</Campo>
                <Campo label="PEC">{d.contatto.pec ? <a className="underline" href={`mailto:${d.contatto.pec}`}>{d.contatto.pec}</a> : '—'}</Campo>
                <Campo label="Cellulare">{d.contatto.cellulare ? <a className="underline" href={`tel:${d.contatto.cellulare}`}>{d.contatto.cellulare}</a> : '—'}</Campo>
              </Scheda>
              <Scheda titolo="Procedura">
                <Campo label="Numero / anno">{val(d.numeroProcedura)} / {val(d.annoProcedura)}</Campo>
                <Campo label="Lotto">{val(d.lotto)}</Campo>
                <Campo label="Id asta">{val(d.idAsta)}</Campo>
              </Scheda>
              <Scheda titolo="Contratto e pagamento">
                <Campo label="Contratto">{etichetta(d.contratto)}</Campo>
                <Campo label="Preferenza cliente">{etichetta(d.preferenzaPagamento)}</Campo>
                <Campo label="Metodo">{etichetta(d.metodoPagamento)}</Campo>
                <Campo label="Pagamento">{etichetta(d.pagamento)}</Campo>
                <Campo label="Notifica post-firma">{val(d.notificaPostFirma)}</Campo>
              </Scheda>
              <Card>
                <CardHeader><CardTitle>Prodotti</CardTitle></CardHeader>
                <CardContent>
                  <Table>
                    <TableHeader>
                      <TableRow>
                        <TableHead>Prodotto</TableHead><TableHead className="text-right">Q.tà</TableHead><TableHead className="text-right">Prezzo</TableHead>
                        <TableHead className="text-right">Sconto</TableHead><TableHead className="text-right">IVA</TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {d.righe.length === 0 && <TableRow><TableCell colSpan={5} className="text-center text-muted-foreground">Nessun prodotto.</TableCell></TableRow>}
                      {d.righe.map((r, i) => (
                        <TableRow key={i}>
                          <TableCell>{r.nome}</TableCell><TableCell className="text-right">{r.quantita}</TableCell><TableCell className="text-right">{euro(r.prezzo)}</TableCell>
                          <TableCell className="text-right">{r.sconto ? r.sconto.toLocaleString('it-IT') : '—'}</TableCell><TableCell className="text-right">{r.aliquotaIva}%</TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </CardContent>
              </Card>
            </div>

            <Card>
              <CardHeader><CardTitle>Timeline</CardTitle></CardHeader>
              <CardContent className="space-y-4">
                <Textarea value={nota} onChange={e => setNota(e.target.value)} placeholder="Aggiungi una nota interna" rows={3} aria-label="Nota interna" />
                <div className="flex justify-end">
                  <Button disabled={scrivi.isPending || !nota.trim()} onClick={aggiungiNota}>Aggiungi nota</Button>
                </div>
                {attivita.length === 0 && !timeline.isPending && <p className="py-6 text-center text-muted-foreground">Nessuna attività.</p>}
                <ol className="relative ml-1.5 border-l">
                  {vista.map(a => (
                    <li key={a.id} className="mb-5 ml-4">
                      <span className={cn('absolute -left-1.5 mt-1.5 size-3 rounded-full ring-4 ring-card', coloreTipo[a.tipo] ?? 'bg-slate-400')} />
                      <time className="text-xs text-muted-foreground">{dataOra(a.data)}</time>
                      <ContenutoAttivita a={a} onApri={a.testo ? () => setSelezionata(a) : undefined} />
                    </li>
                  ))}
                </ol>
                {attivita.length > visibili && (
                  <div className="flex justify-end">
                    <Button variant="outline" onClick={() => setVisibili(v => v + BLOCCO)}>Mostra altre attività ({attivita.length - visibili})</Button>
                  </div>
                )}
              </CardContent>
            </Card>
          </div>

          <Sheet open={!!selezionata} onOpenChange={o => !o && setSelezionata(null)}>
            <SheetContent side="right" className="w-full data-[side=right]:sm:max-w-[50vw]">
              {selezionata && (
                <>
                  <SheetHeader>
                    <SheetTitle>{selezionata.oggetto || nomeTipo(selezionata.tipo)}</SheetTitle>
                    <SheetDescription render={<div />}><Meta a={selezionata} conData /></SheetDescription>
                  </SheetHeader>
                  <div className="flex-1 overflow-auto px-4 pb-4">
                    {eHtml(selezionata.corpo)
                      // sandbox vuoto: niente script; sfondo bianco fisso, le email sono pensate per sfondo chiaro anche col tema scuro
                      ? <iframe className="h-full min-h-[60vh] w-full rounded-md border bg-white" srcDoc={conFontBase(selezionata.corpo!)} sandbox="" title="Contenuto dell'attività" />
                      : <p className="whitespace-pre-wrap wrap-anywhere">{selezionata.testo}</p>}
                  </div>
                </>
              )}
            </SheetContent>
          </Sheet>

          <ForzaStato id={id} statoAttuale={d.statoId} aperto={forzaAperta} onChiudi={() => setForzaAperta(false)} scrivi={scrivi} />
        </>
      )}
    </div>
  )
}

function Meta({ a, conData }: { a: Attivita; conData?: boolean }) {
  return (
    <span className="flex flex-wrap items-center gap-1.5">
      <Badge variant="outline">{nomeTipo(a.tipo)}</Badge>
      {a.direzione && <Badge variant="secondary">{a.direzione}</Badge>}
      <span className="text-sm text-muted-foreground">{a.autore ?? 'sistema'}{conData && ` · ${dataOra(a.data)}`}</span>
    </span>
  )
}

/** Anteprima in timeline: 3 righe di testo; se c'è un corpo, il dettaglio completo si apre nel pannello laterale. */
function ContenutoAttivita({ a, onApri }: { a: AttivitaVista; onApri?: () => void }) {
  const contenuto = (
    <>
      <Meta a={a} />
      {a.oggetto && <strong className="block">{a.oggetto}</strong>}
      {a.testo && <p className="line-clamp-3 whitespace-pre-wrap text-muted-foreground wrap-anywhere">{a.testo}</p>}
    </>
  )
  if (!onApri) return <div className="mt-1 space-y-1">{contenuto}</div>
  return (
    <button type="button" onClick={onApri} className="-mx-1.5 mt-1 block w-full space-y-1 rounded-md px-1.5 py-1 text-left hover:bg-muted focus-visible:bg-muted focus-visible:outline-none">
      {contenuto}
    </button>
  )
}

type Scrittura = ReturnType<typeof useMutation<unknown, Error, { path: string; body: unknown }>>

function ForzaStato({ id, statoAttuale, aperto, onChiudi, scrivi }: { id: string; statoAttuale: number; aperto: boolean; onChiudi: () => void; scrivi: Scrittura }) {
  const stati = useQuery({ queryKey: ['stati'], queryFn: () => api<Stato[]>('/incidenti/stati'), staleTime: Infinity, enabled: aperto })
  const [statoId, setStatoId] = useState<number | null>(null)
  const [motivo, setMotivo] = useState('')
  const opzioni = (stati.data ?? []).filter(s => s.id !== statoAttuale).map(s => ({ value: s.id, label: s.nome }))

  async function forza() {
    if (statoId === null || !motivo.trim()) return
    await scrivi.mutateAsync({ path: `/incidenti/${id}/stato/forza`, body: { statoId, motivo } }).then(() => {
      setStatoId(null)
      setMotivo('')
      onChiudi()
    }, () => {})
  }

  return (
    <Dialog open={aperto} onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Forza stato</DialogTitle>
          <DialogDescription>La forzatura salta le regole di transizione e viene registrata in timeline con il motivo.</DialogDescription>
        </DialogHeader>
        <Select items={opzioni} value={statoId} onValueChange={v => setStatoId(v)}>
          <SelectTrigger className="w-full" aria-label="Nuovo stato"><SelectValue placeholder="Nuovo stato" /></SelectTrigger>
          <SelectContent>{opzioni.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
        </Select>
        <Textarea value={motivo} onChange={e => setMotivo(e.target.value)} rows={3} placeholder="Motivo (obbligatorio)" aria-label="Motivo" />
        {scrivi.error && <Alert variant="destructive"><AlertDescription>{scrivi.error.message}</AlertDescription></Alert>}
        <DialogFooter>
          <Button variant="outline" onClick={onChiudi}>Annulla</Button>
          <Button disabled={scrivi.isPending || statoId === null || !motivo.trim()} onClick={forza}>Forza</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
