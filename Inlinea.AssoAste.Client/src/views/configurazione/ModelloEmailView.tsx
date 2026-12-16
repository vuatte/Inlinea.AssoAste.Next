import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getRouteApi, Link, useBlocker } from '@tanstack/react-router'
import { toast } from 'sonner'
import { ArrowLeft, Download, LoaderCircle, Trash2, Upload } from 'lucide-react'
import { conferma } from '@/components/conferma'
import { EditorEmail, type EditorEmailApi } from '@/components/email/EditorEmail'
import { RigaConCampi } from '@/components/email/RigaConCampi'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import {
  MAX_ALLEGATO, anteprimaModello, caricaAllegato, dettaglioModello, eliminaAllegato, provaModello, ripristinaModello,
  salvaModello, scaricaAllegato, type Anteprima, type CampoEmail, type ModelloEmailDettaglio, type TestoEmail,
} from '@/lib/modelliEmail'

const route = getRouteApi('/configurazione/modelli-email/$codice')
const tipoCampo: Record<string, string> = { Testo: 'Testo', Link: 'Link', Blocco: 'Elenco/tabella', Indirizzo: 'Indirizzo email' }
const idValido = (s: string) => /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(s.trim())
const kb = (n: number) => (n < 1024 * 1024 ? `${Math.ceil(n / 1024)} KB` : `${(n / 1024 / 1024).toFixed(1)} MB`)
const messaggio = (e: unknown, alt: string) => (e instanceof Error ? e.message : alt)
const firma = (t: TestoEmail | null, attivo: boolean) => JSON.stringify([t, attivo])

// Drag and drop: l'HTML trascinato è quello che l'editor riconosce come etichetta (o link), inserito dove si rilascia.
function trascina(e: React.DragEvent, c: CampoEmail) {
  const html = c.tipo === 'Link' ? `<a href="{{${c.chiave}}}">clicca qui</a>` : `<span data-campo="${c.chiave}"></span>`
  e.dataTransfer.setData('text/html', html)
  e.dataTransfer.setData('text/plain', `{{${c.chiave}}}`)
  e.dataTransfer.effectAllowed = 'copy'
}

export function ModelloEmailView() {
  const { codice } = route.useParams()
  const queryClient = useQueryClient()
  const chiave = ['modello-email', codice]
  const modello = useQuery({ queryKey: chiave, queryFn: () => dettaglioModello(codice) })

  const [testo, setTesto] = useState<TestoEmail | null>(null)
  const [attivo, setAttivo] = useState(true)
  const [salvato, setSalvato] = useState('') // firma dell'ultimo stato salvato, per l'avviso "modifiche non salvate"
  const modificato = testo !== null && firma(testo, attivo) !== salvato

  /** Riporta il form allo stato del server (caricamento, dopo salvataggio o ripristino). Gli allegati non lo toccano: le modifiche in corso restano. */
  function azzera(m: ModelloEmailDettaglio) {
    setTesto({ ...m.testo })
    setAttivo(m.attivo)
    setSalvato(firma(m.testo, m.attivo))
  }
  // primo caricamento: stato iniziale impostato durante il render (pattern React), senza un effect e un render in più
  if (modello.data && testo === null) azzera(modello.data)

  async function ricaricaEAzzera() {
    const m = await queryClient.fetchQuery({ queryKey: chiave, queryFn: () => dettaglioModello(codice) })
    azzera(m)
    void queryClient.invalidateQueries({ queryKey: ['modelli-email'] })
  }

  useBlocker({
    shouldBlockFn: async () => !(await conferma({
      titolo: 'Modifiche non salvate', testo: 'Ci sono modifiche non salvate. Uscire comunque?', conferma: 'Esci senza salvare', pericolosa: true,
    })),
    enableBeforeUnload: () => modificato,
    disabled: !modificato,
  })

  const salva = useMutation({
    mutationFn: () => salvaModello(codice, testo!, attivo),
    onSuccess: async () => {
      toast.success('Modello salvato.')
      await ricaricaEAzzera()
    },
  })

  async function ripristina() {
    if (!(await conferma({ titolo: 'Ripristina originale', testo: 'Il testo tornerà quello originale e le modifiche andranno perse. Gli allegati restano.', conferma: 'Ripristina', pericolosa: true }))) return
    try {
      await ripristinaModello(codice)
      await ricaricaEAzzera()
      toast.success('Testo originale ripristinato.')
    } catch (e) { toast.error(messaggio(e, 'Ripristino non riuscito.')) }
  }

  const editorCorpo = useRef<EditorEmailApi>(null)
  const [incidentId, setIncidentId] = useState('') // condiviso da anteprima e prova, come nel client precedente
  const [anteprimaAperta, setAnteprimaAperta] = useState(false)
  const [provaAperta, setProvaAperta] = useState(false)

  const ricaricaAllegati = () => queryClient.invalidateQueries({ queryKey: chiave })
  async function aggiungiAllegato(file: File | undefined) {
    if (!file) return
    if (file.size > MAX_ALLEGATO) { toast.error('Il file supera 10 MB.'); return }
    try { await caricaAllegato(codice, file); await ricaricaAllegati(); toast.success('Allegato caricato.') }
    catch (e) { toast.error(messaggio(e, 'Caricamento non riuscito.')) }
  }
  async function elimina(id: string, nome: string) {
    if (!(await conferma({ titolo: 'Elimina allegato', testo: `Eliminare l'allegato «${nome}»?`, conferma: 'Elimina', pericolosa: true }))) return
    try { await eliminaAllegato(codice, id); await ricaricaAllegati() }
    catch (e) { toast.error(messaggio(e, 'Eliminazione non riuscita.')) }
  }
  async function scarica(id: string, nome: string) {
    try {
      const url = URL.createObjectURL(await scaricaAllegato(codice, id))
      const a = document.createElement('a')
      a.href = url
      a.download = nome
      a.click()
      setTimeout(() => URL.revokeObjectURL(url), 10000)
    } catch (e) { toast.error(messaggio(e, 'Download non riuscito.')) }
  }

  const m = modello.data
  const campi = m?.campi ?? []
  const campiOggetto = campi.filter(c => c.tipo === 'Testo' || c.tipo === 'Indirizzo')
  const campiTesto = campi.filter(c => c.tipo === 'Testo')
  const campiIndirizzo = campi.filter(c => c.tipo === 'Indirizzo')
  const obbligatori = campi.filter(c => c.obbligatorio).map(c => c.etichetta)
  const usatoNelTesto = (k: string) => !!testo && [testo.mittenteIndirizzo, testo.mittenteNome, testo.rispondiA, testo.a, testo.cc, testo.ccn, testo.oggetto, testo.corpo].some(x => x?.includes(`{{${k}}}`))
  const cambia = (parte: Partial<TestoEmail>) => setTesto(t => (t ? { ...t, ...parte } : t))

  return (
    <div className="max-w-350 space-y-4">
      <Button variant="ghost" nativeButton={false} render={<Link to="/configurazione/modelli-email" />}><ArrowLeft />Modelli email</Button>
      {modello.isError && <Alert variant="destructive"><AlertDescription>{modello.error.message}</AlertDescription></Alert>}
      {modello.isPending && <LoaderCircle className="mx-auto mt-10 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />}

      {m && testo && (
        <>
          <div className="flex items-start justify-between gap-4">
            <div>
              <h1 className="text-2xl font-semibold">{m.nome}</h1>
              <p className="text-muted-foreground">{m.descrizione}</p>
            </div>
            <Label className="font-normal"><Switch checked={attivo} onCheckedChange={setAttivo} />{attivo ? 'Attivo' : 'Disattivato'}</Label>
          </div>
          {!attivo && (
            <Alert className="border-amber-500/50 text-amber-900 dark:text-amber-200">
              <AlertDescription className="text-inherit">Modello disattivato: quando il sistema dovrebbe inviarlo, l'email non parte.</AlertDescription>
            </Alert>
          )}

          <Card>
            <CardHeader><CardTitle>Mittente e destinatari</CardTitle></CardHeader>
            <CardContent className="space-y-4">
              <div className="grid gap-x-4 gap-y-3 sm:grid-cols-[repeat(auto-fill,minmax(320px,1fr))]">
                <Voce label="Mittente (indirizzo)"><RigaConCampi etichetta="Mittente (indirizzo)" value={testo.mittenteIndirizzo} onChange={v => cambia({ mittenteIndirizzo: v })} campi={campiIndirizzo} /></Voce>
                <Voce label="Mittente (nome mostrato)"><RigaConCampi etichetta="Mittente (nome mostrato)" value={testo.mittenteNome} onChange={v => cambia({ mittenteNome: v })} campi={campiTesto} /></Voce>
                <Voce label="Rispondi a"><RigaConCampi etichetta="Rispondi a" value={testo.rispondiA} onChange={v => cambia({ rispondiA: v })} campi={campiIndirizzo} /></Voce>
                <Voce label="A (più indirizzi separati da ;)"><RigaConCampi etichetta="A" value={testo.a} onChange={v => cambia({ a: v })} campi={campiIndirizzo} /></Voce>
                <Voce label="Cc"><RigaConCampi etichetta="Cc" value={testo.cc} onChange={v => cambia({ cc: v })} campi={campiIndirizzo} /></Voce>
                <Voce label="Ccn (copia nascosta)"><RigaConCampi etichetta="Ccn" value={testo.ccn} onChange={v => cambia({ ccn: v })} campi={campiIndirizzo} /></Voce>
              </div>
              <div className="flex flex-wrap gap-x-6 gap-y-1">
                <Label className="font-normal"><Checkbox checked={testo.ccnGenerale} onCheckedChange={v => cambia({ ccnGenerale: v })} />Aggiungi la copia nascosta generale</Label>
                <Label className="font-normal"><Checkbox checked={testo.unaPerDestinatario} onCheckedChange={v => cambia({ unaPerDestinatario: v })} />Un'email separata per ogni destinatario in "A"</Label>
              </div>
            </CardContent>
          </Card>

          <Card>
            <CardHeader><CardTitle>Contenuto</CardTitle></CardHeader>
            <CardContent className="space-y-4">
              <Voce label="Oggetto"><RigaConCampi etichetta="Oggetto" value={testo.oggetto} onChange={v => cambia({ oggetto: v })} campi={campiOggetto} /></Voce>
              <Voce label="Testo">
                <EditorEmail ref={editorCorpo} value={testo.corpo} onChange={v => cambia({ corpo: v })} campi={campi} />
                {obbligatori.length > 0 && <p className="text-sm text-muted-foreground">Campi obbligatori: {obbligatori.join(', ')}.</p>}
              </Voce>
            </CardContent>
          </Card>

          <Card>
            <CardHeader><CardTitle>Campi disponibili per questo modello</CardTitle></CardHeader>
            <CardContent className="space-y-2">
              <Table>
                <TableHeader>
                  <TableRow><TableHead>Campo</TableHead><TableHead>Tipo</TableHead><TableHead>Esempio</TableHead><TableHead className="text-center">Nel modello</TableHead><TableHead /></TableRow>
                </TableHeader>
                <TableBody>
                  {campi.map(c => (
                    <TableRow key={c.chiave}>
                      <TableCell>
                        <span draggable title="Trascina nel testo, nell'oggetto o nei destinatari" onDragStart={e => trascina(e, c)} className="cursor-grab active:cursor-grabbing">
                          <Badge variant="outline">⠿ {c.etichetta}</Badge>
                        </span>
                        {c.obbligatorio && <Badge variant="destructive" className="ml-1.5">obbligatorio</Badge>}
                      </TableCell>
                      <TableCell>{tipoCampo[c.tipo] ?? c.tipo}</TableCell>
                      <TableCell className="whitespace-normal text-muted-foreground">{c.tipo === 'Blocco' ? '(costruito dal sistema)' : c.esempio}</TableCell>
                      <TableCell className="text-center">{usatoNelTesto(c.chiave) && <span aria-label="Usato">✓</span>}</TableCell>
                      <TableCell className="text-right">
                        <Button size="sm" variant="link" onClick={() => (c.tipo === 'Link' ? editorCorpo.current?.inserisciLink(c.chiave, 'clicca qui') : editorCorpo.current?.inserisci(c.chiave))}>
                          {c.tipo === 'Link' ? 'Inserisci link' : 'Inserisci'}
                        </Button>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
              <p className="text-sm text-muted-foreground">Trascina un campo dove vuoi (testo, oggetto, destinatari), oppure usa "Inserisci" per aggiungerlo dove si trova il cursore nel testo. Le etichette già nel testo si possono spostare trascinandole.</p>
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Allegati</CardTitle>
              <CardDescription>Inviati con ogni email di questo modello, max 10 MB ciascuno.</CardDescription>
            </CardHeader>
            <CardContent className="space-y-3">
              {m.allegati.length === 0 && <p className="text-sm text-muted-foreground">Nessun allegato.</p>}
              <ul>
                {m.allegati.map(a => (
                  <li key={a.id} className="flex items-center justify-between border-b py-0.5">
                    <span>{a.nomeFile} <small className="text-muted-foreground">({kb(a.dimensione)})</small></span>
                    <span>
                      <Button size="sm" variant="ghost" onClick={() => scarica(a.id, a.nomeFile)}><Download />Scarica</Button>
                      <Button size="sm" variant="ghost" className="text-destructive" onClick={() => elimina(a.id, a.nomeFile)}><Trash2 />Elimina</Button>
                    </span>
                  </li>
                ))}
              </ul>
              <Button size="sm" variant="outline" nativeButton={false} render={<label />} className="w-fit cursor-pointer">
                <Upload />Aggiungi allegato
                <input type="file" className="sr-only" onChange={e => { void aggiungiAllegato(e.target.files?.[0]); e.target.value = '' }} />
              </Button>
            </CardContent>
          </Card>

          {salva.error && <Alert variant="destructive"><AlertDescription>{messaggio(salva.error, 'Salvataggio non riuscito.')}</AlertDescription></Alert>}
          <div className="sticky bottom-0 flex items-center gap-2 border-t bg-background py-3">
            <Button variant="outline" onClick={() => setAnteprimaAperta(true)}>Anteprima</Button>
            <Button variant="outline" onClick={() => setProvaAperta(true)}>Invia prova</Button>
            <Button variant="outline" className="text-amber-700 dark:text-amber-300" onClick={ripristina}>Ripristina originale</Button>
            <span className="flex-1" />
            {modificato && <span className="text-sm text-muted-foreground">Modifiche non salvate</span>}
            <Button disabled={!modificato || salva.isPending} onClick={() => salva.mutate()}>{salva.isPending && <LoaderCircle className="animate-spin" />}Salva</Button>
          </div>

          <DialogAnteprima aperta={anteprimaAperta} onChiudi={() => setAnteprimaAperta(false)} codice={codice} testo={testo} incidentId={incidentId} setIncidentId={setIncidentId} />
          <DialogProva aperta={provaAperta} onChiudi={() => setProvaAperta(false)} codice={codice} testo={testo} incidentId={incidentId} />
        </>
      )}
    </div>
  )
}

function Voce({ label, children }: { label: string; children: ReactNode }) {
  return <div className="flex min-w-0 flex-col gap-1.5"><span className="text-sm font-medium">{label}</span>{children}</div>
}

/** Anteprima con valori di esempio o con una richiesta reale (ID). */
function DialogAnteprima({ aperta, onChiudi, codice, testo, incidentId, setIncidentId }: {
  aperta: boolean; onChiudi: () => void; codice: string; testo: TestoEmail; incidentId: string; setIncidentId: (v: string) => void
}) {
  const [anteprima, setAnteprima] = useState<Anteprima | null>(null)
  const [errore, setErrore] = useState('')

  async function aggiorna() {
    setErrore('')
    if (incidentId.trim() && !idValido(incidentId)) { setErrore('ID richiesta non valido.'); return }
    try { setAnteprima(await anteprimaModello(codice, testo, incidentId.trim() || null)) }
    catch (e) { setAnteprima(null); setErrore(messaggio(e, 'Anteprima non riuscita.')) }
  }
  // si aggiorna a ogni apertura, con le modifiche non salvate (chiamata di rete: è sincronizzazione con l'esterno, non stato derivato)
  // eslint-disable-next-line react-hooks/exhaustive-deps, react/set-state-in-effect -- solo all'apertura, non a ogni modifica del testo
  useEffect(() => { if (aperta) void aggiorna() }, [aperta])

  return (
    <Dialog open={aperta} onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-3xl">
        <DialogHeader><DialogTitle>Anteprima</DialogTitle></DialogHeader>
        <form className="flex gap-2" onSubmit={e => { e.preventDefault(); void aggiorna() }}>
          <Input value={incidentId} onChange={e => setIncidentId(e.target.value)} placeholder="ID di una richiesta reale (facoltativo)" className="max-w-96" aria-label="ID richiesta" />
          <Button type="submit" variant="outline">Aggiorna</Button>
        </form>
        {errore && <Alert variant="destructive"><AlertDescription>{errore}</AlertDescription></Alert>}
        {anteprima && (
          <div className="min-w-0 space-y-1 text-sm">
            <p><strong>A:</strong> {anteprima.a.join(', ')}{anteprima.cc.length > 0 && <> · <strong>Cc:</strong> {anteprima.cc.join(', ')}</>}</p>
            <p><strong>Oggetto:</strong> {anteprima.oggetto}</p>
            {/* sandbox vuoto: niente script; sfondo bianco fisso, le email sono pensate per sfondo chiaro */}
            <iframe className="h-[62vh] w-full rounded-md border bg-white" srcDoc={anteprima.html} sandbox="" title="Anteprima email" />
          </div>
        )}
      </DialogContent>
    </Dialog>
  )
}

function DialogProva({ aperta, onChiudi, codice, testo, incidentId }: { aperta: boolean; onChiudi: () => void; codice: string; testo: TestoEmail; incidentId: string }) {
  const [indirizzo, setIndirizzo] = useState('')
  const invia = useMutation({
    mutationFn: () => provaModello(codice, testo, incidentId.trim() && idValido(incidentId) ? incidentId.trim() : null, indirizzo),
    onSuccess: r => { toast.success(`Email di prova inviata a ${r.destinatari.join(', ')}.`); onChiudi() },
    onError: e => toast.error(messaggio(e, 'Invio non riuscito.')),
  })
  const invio = (e: FormEvent) => { e.preventDefault(); if (indirizzo.trim()) invia.mutate() }

  return (
    <Dialog open={aperta} onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-md">
        <form onSubmit={invio} className="grid gap-4">
          <DialogHeader>
            <DialogTitle>Invia prova</DialogTitle>
            <DialogDescription>L'email parte solo all'indirizzo indicato, con l'oggetto preceduto da [PROVA]. Usa le modifiche non ancora salvate.</DialogDescription>
          </DialogHeader>
          <Input value={indirizzo} onChange={e => setIndirizzo(e.target.value)} placeholder="nome@assoaste.it" aria-label="Indirizzo email" type="email" />
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onChiudi}>Annulla</Button>
            <Button type="submit" disabled={invia.isPending || !indirizzo.trim()}>{invia.isPending && <LoaderCircle className="animate-spin" />}Invia</Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
