import { lazy, Suspense, useState, type ReactNode } from 'react'
import { conferma } from '@/components/conferma'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getRouteApi, Link } from '@tanstack/react-router'
import { ArrowLeft, AtSign, History, Ticket, CalendarDays, CreditCard, FilePen, Gavel, LoaderCircle, Mail, Package, Paperclip, Phone, UserRound } from 'lucide-react'
import { toast } from 'sonner'
import { api, apiBlob, apiForm, etichetta, type AllegatoAttivita, type Assegnatario, type Attivita, type Dettaglio, type Stato } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Textarea } from '@/components/ui/textarea'
import { cn } from '@/lib/utils'
import { meQuery, usePermessi } from '@/lib/auth'
import { dataOra, val } from '@/lib/formato'
import { classiEsito, classiStato, classiTipoAttivita } from '@/lib/stati'
import { anteprimaContrattoRichiesta, apriPdf, testoContrattoRichiesta } from '@/lib/contratto'
import type { CampoEmail } from '@/lib/modelliEmail'
import { NotificaStaff } from '@/components/NotificaStaff'
import { ProdottiRichiesta } from './ProdottiRichiesta'

const route = getRouteApi('/richieste/$id')
// Tiptap fuori dal bundle iniziale (la scheda richiesta ci sta): l'editor si carica solo se si modifica il testo del contratto.
const EditorEmail = lazy(() => import('@/components/email/EditorEmail').then(m => ({ default: m.EditorEmail })))

// Etichette leggibili per gli eventi staff (i nomi tecnici sono quelli della tabella TransizioneStato).
const etichette: Record<string, string> = { LavorazioneIniziata: 'Inizia lavorazione', Completata: 'Segna come completata', Annullata: 'Annulla richiesta' }
// Colore in timeline per tipo di attività (TipoAttivita del Backend).
const coloreTipo: Record<string, string> = {
  Email: 'bg-orange-500', Nota: 'bg-amber-500', Telefonata: 'bg-emerald-500', CambioStato: 'bg-violet-500', Sistema: 'bg-slate-400',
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

/** L'utente corrente è tra gli assegnatari? Gli account di dominio non distinguono maiuscole e minuscole. */
const sonoTra = (assegnatari: Assegnatario[], account: string | undefined) =>
  !!account && assegnatari.some(a => a.account.toUpperCase() === account.toUpperCase())

/** Titolo di card: icona colorata, testo marcato e linea di separazione dal contenuto. */
function TitoloCard({ icona, children }: { icona: ReactNode; children: ReactNode }) {
  return (
    // -mt annulla il padding superiore della Card: lo sfondo arriva fino al bordo
    <CardHeader className="-mt-(--card-spacing) border-b bg-muted/60 pt-(--card-spacing)">
      <CardTitle className="flex flex-wrap items-center gap-2 font-semibold">
        <span className="flex size-7 items-center justify-center rounded-md bg-primary/10 text-primary [&_svg]:size-4">{icona}</span>
        {children}
      </CardTitle>
    </CardHeader>
  )
}

/** Etichetta piccola sopra, valore sotto: per card strette (mezza colonna). */
function Info({ label, children }: { label: string; children: ReactNode }) {
  return <div className="min-w-0"><div className="text-xs text-muted-foreground">{label}</div><div className="wrap-anywhere">{children}</div></div>
}

/** Riquadro di stato (contratto o pagamento) con badge colorato. */
function Esito({ icona, label, valore }: { icona: ReactNode; label: string; valore: string | null }) {
  return (
    <div className="flex items-center gap-3 rounded-lg border p-3">
      <span className="flex size-9 shrink-0 items-center justify-center rounded-md bg-muted text-muted-foreground [&_svg]:size-4.5">{icona}</span>
      <div className="min-w-0">
        <div className="text-xs text-muted-foreground">{label}</div>
        <Badge className={cn('mt-0.5 border-transparent', classiEsito(valore))}>{etichetta(valore)}</Badge>
      </div>
    </div>
  )
}

function Contatto({ icona, label, valore, href }: { icona: ReactNode; label: string; valore: string | null; href: string }) {
  return (
    <div className="flex items-center gap-2.5 text-sm">
      <span className="text-muted-foreground [&_svg]:size-4" title={label}>{icona}</span>
      <span className="sr-only">{label}: </span>
      {valore ? <a className="min-w-0 wrap-anywhere hover:underline" href={href}>{valore}</a> : <span className="text-muted-foreground">—</span>}
    </div>
  )
}

type AttivitaVista = Attivita & { testo: string }
const BLOCCO = 20

export function RichiestaView() {
  const { id } = route.useParams()
  const queryClient = useQueryClient()
  const can = usePermessi()
  // Ricarica ogni 30 s (solo con la scheda visibile): firma e pagamento arrivano dal webhook DocuSign.
  const dettaglio = useQuery({ queryKey: ['richiesta', id], queryFn: () => api<Dettaglio>(`/incidenti/${id}`), refetchInterval: 30_000 })
  const timeline = useQuery({ queryKey: ['richiesta', id, 'timeline'], queryFn: () => api<Attivita[]>(`/incidenti/${id}/timeline`), refetchInterval: 30_000 })

  const me = useQuery(meQuery)

  // Scritture: dopo il successo si ricaricano scheda, timeline ed elenco (l'azione può aver cambiato stato e assegnatario);
  // gli errori (es. 409 transizione non ammessa) restano visibili sopra la scheda.
  const scrivi = useMutation({
    // FormData = caricamento di un file (es. contabile del bonifico)
    mutationFn: ({ path, body, method = 'POST' }: { path: string; body: unknown; method?: 'POST' | 'PUT' | 'DELETE' }) =>
      body instanceof FormData ? apiForm(path, body) : api(path, { method, body: method === 'DELETE' ? undefined : JSON.stringify(body) }),
    // onSettled: anche dopo un errore la scheda va ricaricata (es. 409 di Invia con canale AssoAste: busta creata e stato già cambiato)
    onSettled: () => Promise.all([
      queryClient.invalidateQueries({ queryKey: ['richiesta', id] }),
      queryClient.invalidateQueries({ queryKey: ['richieste'] }),
    ]),
  })

  const [nota, setNota] = useState('')
  const [fileNota, setFileNota] = useState<File | null>(null)
  const [visibili, setVisibili] = useState(BLOCCO)
  const [selezionata, setSelezionata] = useState<AttivitaVista | null>(null)
  const [forzaAperta, setForzaAperta] = useState(false)
  const [assegnatariAperto, setAssegnatariAperto] = useState(false)
  const [invioAperto, setInvioAperto] = useState(false)
  const [notificaAperta, setNotificaAperta] = useState(false)
  // Link restituito dall'invio: in stato locale, così il refetch ogni 30 s non lo cancella.
  const [linkPagamento, setLinkPagamento] = useState<string | null>(null)
  const [motivoAperto, setMotivoAperto] = useState<'pagato' | 'respingi' | 'annulla' | 'annullaRichiesta' | null>(null)
  const [scaricando, setScaricando] = useState(false)

  const d = dettaglio.data
  if (dettaglio.isPending) return <LoaderCircle className="mx-auto mt-16 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />

  const errore = dettaglio.error ?? timeline.error ?? scrivi.error
  const attivita = timeline.data ?? []
  const vista: AttivitaVista[] = attivita.slice(0, visibili).map(a => ({ ...a, testo: a.corpo ? testo(a.corpo) : '' }))
  const cliente = d ? [d.contatto.cognome, d.contatto.nome, d.contatto.ragioneSociale].filter(Boolean).join(' ') : ''

  async function aggiungiNota() {
    if (!nota.trim() && !fileNota) return
    const form = new FormData()
    form.append('testo', nota)
    if (fileNota) form.append('file', fileNota)
    await scrivi.mutateAsync({ path: `/incidenti/${id}/note`, body: form }).then(() => { setNota(''); setFileNota(null) }, () => {})
  }

  return (
    <div className="max-w-350 space-y-4">
      <Button variant="ghost" nativeButton={false} render={<Link to="/" />}><ArrowLeft />Richieste</Button>
      {errore && <Alert variant="destructive"><AlertDescription>{errore.message}</AlertDescription></Alert>}

      {d && (
        <>
          <Card>
            <TitoloCard icona={<Ticket />}>
              <h1 className="text-lg font-semibold">Richiesta {d.ticket}</h1>
              <Badge className={cn('border-transparent', classiStato(d.statoId))}>{d.stato}</Badge>
            </TitoloCard>
            <CardContent className="flex flex-wrap items-start justify-between gap-4">
            <div className="min-w-0 space-y-1.5">
              <p className="text-base">{d.titolo ?? <span className="text-muted-foreground">Senza titolo</span>}</p>
              <div className="flex flex-wrap gap-x-5 gap-y-1 text-sm text-muted-foreground">
                <span className="inline-flex items-center gap-1.5"><CalendarDays className="size-4" />Creata il {dataOra(d.creatoIl)}</span>
                <span className="inline-flex items-center gap-1.5">
                  <UserRound className="size-4" />
                  {d.assegnatari.length
                    ? <>Assegnata a <strong className="font-medium text-foreground">{d.assegnatari.map(a => a.nome).join(', ')}</strong></>
                    : 'Non assegnata'}
                </span>
              </div>
            </div>
            <div className="flex flex-wrap gap-2">
              {sonoTra(d.assegnatari, me.data?.account)
                ? <Button variant="secondary" disabled={scrivi.isPending} onClick={() => scrivi.mutate({ path: `/incidenti/${id}/presa-in-carico`, body: null, method: 'DELETE' })}>Lascio</Button>
                : <Button variant="secondary" disabled={scrivi.isPending} onClick={() => scrivi.mutate({ path: `/incidenti/${id}/presa-in-carico`, body: {} })}>Prendo in carico</Button>}
              {can('richieste.gestisci') && (
                <Button variant="outline" disabled={scrivi.isPending} onClick={() => setAssegnatariAperto(true)}>Assegnatari…</Button>
              )}
              {can('richieste.gestisci') && (
                <Button variant="outline" onClick={() => setNotificaAperta(true)}>Notifica allo staff</Button>
              )}
              {d.azioni.map(a => (
                <Button key={a} disabled={scrivi.isPending} onClick={() => a === 'Annullata'
                  ? setMotivoAperto('annullaRichiesta')
                  : scrivi.mutate({ path: `/incidenti/${id}/stato`, body: { evento: a } })}>{etichette[a] ?? a}</Button>
              ))}
              <Button variant="outline" disabled={scrivi.isPending} onClick={() => setForzaAperta(true)}>Forza stato…</Button>
            </div>
            </CardContent>
            {d.descrizione && (
              <CardContent className="border-t pt-4">
                <div className="mb-1 text-xs font-medium tracking-wide text-muted-foreground uppercase">Descrizione</div>
                <p className="whitespace-pre-wrap">{d.descrizione}</p>
              </CardContent>
            )}
          </Card>

          <div className="grid items-start gap-4 min-[1100px]:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
            <div className="flex flex-col gap-4">
              <Card>
                <TitoloCard icona={<FilePen />}>Contratto e pagamento</TitoloCard>
                <CardContent className="space-y-4">
                  <div className="grid gap-3 sm:grid-cols-2">
                    <Esito icona={<FilePen />} label="Contratto" valore={d.contratto} />
                    <Esito icona={<CreditCard />} label="Pagamento" valore={d.pagamento} />
                  </div>
                  {d.pagamento === 'ContabileDaVerificare' && (
                    <Alert className="border-amber-500/50 text-amber-900 dark:text-amber-200">
                      <AlertDescription className="text-inherit">Il cliente ha caricato la contabile del bonifico: aprila dalla timeline (graffetta), poi conferma il pagamento o respingi la contabile.</AlertDescription>
                    </Alert>
                  )}
                  {linkPagamento && d.metodoPagamento === 'CartaLink' && (
                    <div className="flex flex-wrap items-center gap-2 rounded-lg border p-3 text-sm">
                      <span className="shrink-0">Link di pagamento:</span>
                      <a href={linkPagamento} target="_blank" rel="noreferrer" className="min-w-0 flex-1 truncate hover:underline">{linkPagamento}</a>
                      <Button size="sm" variant="outline" onClick={() => navigator.clipboard.writeText(linkPagamento).then(() => toast.success('Link copiato'), () => toast.error('Copia non riuscita.'))}>Copia</Button>
                    </div>
                  )}
                  <div className="grid gap-x-4 gap-y-3 sm:grid-cols-3">
                    <Info label="Preferenza cliente">{etichetta(d.preferenzaPagamento)}</Info>
                    <Info label="Metodo">
                      {can('richieste.gestisci') && d.statoId === IN_ATTESA_ATTIVAZIONE && d.contratto === 'Firmato' && d.pagamento !== 'Pagato' && d.pagamento !== 'ContabileDaVerificare' ? (
                        // Dopo la firma solo bonifico o link Stripe; "Carta" resta tra gli items solo per mostrarne l'etichetta.
                        <Select items={METODI_DOPO_FIRMA.concat({ value: 'Carta', label: etichetta('Carta') })} value={d.metodoPagamento} disabled={scrivi.isPending}
                          onValueChange={v => v && scrivi.mutate({ path: `/incidenti/${id}/pagamento/metodo`, body: { metodo: v } }, { onSuccess: () => toast.success('Metodo di pagamento cambiato') })}>
                          <SelectTrigger size="sm" className="w-full" aria-label="Metodo di pagamento"><SelectValue placeholder="—" /></SelectTrigger>
                          <SelectContent>{METODI_DOPO_FIRMA.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
                        </Select>
                      ) : etichetta(d.metodoPagamento)}
                    </Info>
                    <Info label="Notifica post-firma">{val(d.notificaPostFirma)}</Info>
                  </div>
                </CardContent>
                {can('richieste.gestisci') && (
                <CardFooter className="flex-wrap gap-2">
                  <Button variant="outline" size="sm" disabled={scaricando} onClick={() => {
                    setScaricando(true)
                    mostraContratto(id, d.ticket).catch((e: Error) => toast.error(e.message)).finally(() => setScaricando(false))
                  }}>
                    {scaricando && <LoaderCircle className="animate-spin" aria-hidden />}
                    {scaricando ? 'Preparazione…' : 'Anteprima contratto'}
                  </Button>
                  {d.statoId === IN_ATTESA_ATTIVAZIONE && (
                    <Button size="sm" variant={d.contratto === 'Firmato' ? 'outline' : 'default'} disabled={scrivi.isPending} onClick={() => setInvioAperto(true)}>{d.contratto === 'Inviato' || d.contratto === 'Firmato' ? 'Reinvia per la firma' : 'Invia per la firma'}</Button>
                  )}
                  {d.statoId === IN_ATTESA_ATTIVAZIONE && d.contratto === 'Inviato' && d.pagamento !== 'Pagato' && (
                    <Button size="sm" variant="outline" disabled={scrivi.isPending} onClick={async () => {
                      if (await conferma({ titolo: 'Rimanda email di firma', testo: 'Il cliente riceverà di nuovo l\'email per firmare il contratto.', conferma: 'Rimanda' }))
                        scrivi.mutate({ path: `/incidenti/${id}/contratto/rimanda-email`, body: {} }, { onSuccess: () => toast.success('Email di firma rimandata') })
                    }}>Rimanda email di firma</Button>
                  )}
                  {d.contratto === 'Inviato' && (
                    <Button size="sm" variant="outline" className="text-destructive" disabled={scrivi.isPending} onClick={() => setMotivoAperto('annulla')}>Annulla busta</Button>
                  )}
                  {d.pagamento === 'ContabileDaVerificare' && (
                    <>
                      <Button size="sm" disabled={scrivi.isPending} onClick={async () => {
                        if (await conferma({ titolo: 'Conferma pagamento', testo: 'La contabile è corretta? Il pagamento risulterà ricevuto e, con il contratto firmato, la richiesta si attiva.', conferma: 'Conferma pagamento' }))
                          scrivi.mutate({ path: `/incidenti/${id}/pagamento/conferma-contabile`, body: {} })
                      }}>Conferma pagamento</Button>
                      <Button size="sm" variant="outline" className="text-destructive" disabled={scrivi.isPending} onClick={() => setMotivoAperto('respingi')}>Respingi contabile</Button>
                    </>
                  )}
                  {d.contratto === 'Firmato' && d.pagamento !== 'Pagato' && (
                    <>
                      {d.metodoPagamento === 'Bonifico' && <Button size="sm" variant="outline" disabled={scrivi.isPending} nativeButton={false} render={<label />} className="cursor-pointer">
                        Carica contabile
                        <input type="file" accept=".pdf,.jpg,.jpeg,.png" className="sr-only" onChange={e => {
                          const file = e.target.files?.[0]
                          e.target.value = ''
                          if (!file) return
                          if (file.size > 5 * 1024 * 1024) { toast.error('Il file non può superare 5 MB.'); return }
                          const form = new FormData()
                          form.append('file', file)
                          scrivi.mutate({ path: `/incidenti/${id}/pagamento/contabile`, body: form }, { onSuccess: () => toast.success('Contabile caricata: ora è da verificare.') })
                        }} />
                      </Button>}
                      {/* Per passare a carta si cambia prima il metodo: il link non deve riportare a Stripe una pratica a bonifico. */}
                      {d.statoId === IN_ATTESA_ATTIVAZIONE && d.metodoPagamento === 'CartaLink' && (
                        <Button size="sm" disabled={scrivi.isPending} onClick={async () => {
                          if (await conferma({ titolo: 'Invia link di pagamento', testo: 'Il cliente riceverà un\'email con il link per pagare con carta.', conferma: 'Invia' }))
                            scrivi.mutate({ path: `/incidenti/${id}/pagamento/link`, body: {} }, {
                              onSuccess: r => { setLinkPagamento((r as { url: string }).url); toast.success('Link di pagamento inviato') },
                            })
                        }}>Invia link di pagamento</Button>
                      )}
                      {d.pagamento !== 'ContabileDaVerificare' && (
                        <Button size="sm" variant="outline" disabled={scrivi.isPending} onClick={() => setMotivoAperto('pagato')}>Segna come pagato</Button>
                      )}
                    </>
                  )}
                </CardFooter>
                )}
              </Card>

              <div className="grid items-start gap-4 md:grid-cols-2">
                <Card>
                  <TitoloCard icona={<UserRound />}>Cliente</TitoloCard>
                  <CardContent className="space-y-3">
                    <p className="text-base font-medium">
                      {can('clienti.visualizza') ? <Link to="/clienti/$id" params={{ id: d.contatto.id }} className="hover:underline">{val(cliente)}</Link> : val(cliente)}
                    </p>
                    <Contatto icona={<Mail />} label="Email" valore={d.contatto.email} href={`mailto:${d.contatto.email}`} />
                    <Contatto icona={<AtSign />} label="PEC" valore={d.contatto.pec} href={`mailto:${d.contatto.pec}`} />
                    <Contatto icona={<Phone />} label="Cellulare" valore={d.contatto.cellulare} href={`tel:${d.contatto.cellulare}`} />
                  </CardContent>
                </Card>
                <Card>
                  <TitoloCard icona={<Gavel />}>Procedura</TitoloCard>
                  <CardContent className="grid grid-cols-2 gap-x-4 gap-y-3">
                    <Info label="Tribunale">{val(d.tribunale)}</Info>
                    <Info label="Numero / anno">{val(d.numeroProcedura)} / {val(d.annoProcedura)}</Info>
                    <Info label="Lotto">{val(d.lotto)}</Info>
                    <Info label="Id asta">{val(d.idAsta)}</Info>
                  </CardContent>
                </Card>
              </div>

              <Card>
                <TitoloCard icona={<Package />}>Prodotti</TitoloCard>
                <CardContent>
                  <ProdottiRichiesta id={id} d={d} gestisce={can('richieste.gestisci')} scrivi={scrivi} />
                </CardContent>
              </Card>
            </div>

            <Card>
              <TitoloCard icona={<History />}>Timeline</TitoloCard>
              <CardContent className="space-y-4">
                <Textarea value={nota} onChange={e => setNota(e.target.value)} placeholder="Aggiungi una nota interna" rows={3} aria-label="Nota interna" />
                <div className="flex flex-wrap items-center justify-end gap-2">
                  {fileNota ? (
                    <span className="inline-flex min-w-0 items-center gap-1 text-sm text-muted-foreground">
                      <Paperclip className="size-3.5 shrink-0" /><span className="truncate">{fileNota.name}</span>
                      <Button size="sm" variant="ghost" aria-label="Togli allegato" onClick={() => setFileNota(null)}>Togli</Button>
                    </span>
                  ) : (
                    <Button variant="outline" nativeButton={false} render={<label />} className="cursor-pointer">
                      <Paperclip />Allega file
                      <input type="file" className="sr-only" onChange={e => {
                        const file = e.target.files?.[0]
                        e.target.value = ''
                        if (!file) return
                        if (file.size > 10 * 1024 * 1024) { toast.error('Il file non può superare 10 MB.'); return }
                        setFileNota(file)
                      }} />
                    </Button>
                  )}
                  <Button disabled={scrivi.isPending || (!nota.trim() && !fileNota)} onClick={aggiungiNota}>Aggiungi nota</Button>
                </div>
                {attivita.length === 0 && !timeline.isPending && <p className="py-6 text-center text-muted-foreground">Nessuna attività.</p>}
                {/* scorrimento interno: la pagina non si allunga con la storia della richiesta; pl/pt per non tagliare pallini e anello */}
                <div className="max-h-[65vh] overflow-y-auto pt-1 pl-1 pr-2">
                <ol className="relative ml-1.5 border-l">
                  {vista.map(a => (
                    <li key={a.id} className="mb-5 ml-4">
                      <span className={cn('absolute -left-1.5 mt-1.5 size-3 rounded-full ring-4 ring-card', coloreTipo[a.tipo] ?? 'bg-slate-400')} />
                      <time className="text-xs text-muted-foreground">{dataOra(a.data)}</time>
                      <ContenutoAttivita a={a} onApri={a.testo || a.allegati.length > 0 ? () => setSelezionata(a) : undefined} />
                    </li>
                  ))}
                </ol>
                {attivita.length > visibili && (
                  <div className="flex justify-end">
                    <Button variant="outline" onClick={() => setVisibili(v => v + BLOCCO)}>Mostra altre attività ({attivita.length - visibili})</Button>
                  </div>
                )}
                </div>
              </CardContent>
            </Card>
          </div>

          <Sheet open={!!selezionata} onOpenChange={o => !o && setSelezionata(null)}>
            {/* larghezza sulle email: i template sono larghi al massimo 600px (+ margini iframe e scrollbar) */}
            <SheetContent side="right" className="w-full data-[side=right]:sm:max-w-170">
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
                  {selezionata.allegati.length > 0 && (
                    <div className="border-t px-4 py-3">
                      <p className="mb-1 text-sm font-medium">Allegati</p>
                      <ul>
                        {selezionata.allegati.map(x => (
                          <li key={x.id}>
                            <Button variant="link" className="h-auto p-0" onClick={() => apriAllegato(id, x).catch((e: Error) => toast.error(e.message))}>
                              <Paperclip />{x.nomeFile}
                            </Button>
                            <span className="ml-2 text-sm text-muted-foreground">{dimensione(x.dimensione)}</span>
                          </li>
                        ))}
                      </ul>
                    </div>
                  )}
                </>
              )}
            </SheetContent>
          </Sheet>

          <ForzaStato id={id} statoAttuale={d.statoId} senzaAnnullata={d.azioni.includes('Annullata')} aperto={forzaAperta} onChiudi={() => setForzaAperta(false)} scrivi={scrivi} />
          <GestisciAssegnatari id={id} assegnatari={d.assegnatari} aperto={assegnatariAperto} onChiudi={() => setAssegnatariAperto(false)} scrivi={scrivi} />
          <NotificaStaff id={id} aperto={notificaAperta} onChiudi={() => setNotificaAperta(false)} />
          <InviaContratto id={id} ticket={d.ticket} preferenza={d.preferenzaPagamento} firmato={d.contratto === 'Firmato'} aperto={invioAperto} onChiudi={() => setInvioAperto(false)} scrivi={scrivi} />
          <DialogMotivo aperto={motivoAperto === 'pagato'} onChiudi={() => setMotivoAperto(null)} scrivi={scrivi}
            path={`/incidenti/${id}/pagamento/segna-pagato`} titolo="Segna come pagato" pulsante="Conferma pagamento"
            descrizione="Registra un pagamento arrivato per altre vie (es. bonifico senza contabile). Con contratto firmato e pagamento registrato la richiesta si attiva."
            segnaposto="Motivo (obbligatorio), es. bonifico ricevuto il…" />
          <DialogMotivo aperto={motivoAperto === 'annulla'} onChiudi={() => setMotivoAperto(null)} scrivi={scrivi}
            path={`/incidenti/${id}/contratto/annulla`} titolo="Annulla la busta DocuSign" pulsante="Annulla busta" pericolosa maxLength={200}
            descrizione="Il cliente non potrà più firmare questa busta. Il contratto torna da inviare. Il motivo viene inviato a DocuSign e il cliente può vederlo nella sua notifica di annullamento."
            segnaposto="Motivo (obbligatorio)" />
          <DialogMotivo aperto={motivoAperto === 'respingi'} onChiudi={() => setMotivoAperto(null)} scrivi={scrivi}
            path={`/incidenti/${id}/pagamento/respingi-contabile`} titolo="Respingi la contabile" pulsante="Respingi e avvisa il cliente" pericolosa
            descrizione="Il cliente riceve un'email con il motivo e l'invito a caricare una nuova contabile."
            segnaposto="Motivo (obbligatorio, lo legge il cliente), es. l'importo non corrisponde al totale" />
          <DialogMotivo aperto={motivoAperto === 'annullaRichiesta'} onChiudi={() => setMotivoAperto(null)} scrivi={scrivi}
            path={`/incidenti/${id}/stato`} corpo={{ evento: 'Annullata' }} titolo={`Annulla la richiesta ${d.ticket}`} pulsante="Annulla richiesta" pericolosa
            descrizione="La richiesta passa ad Annullata; se c'è una busta DocuSign in attesa di firma viene annullata. Il motivo resta in timeline."
            segnaposto="Motivo (obbligatorio), es. il cliente ha rinunciato" />
        </>
      )}
    </div>
  )
}

function Meta({ a, conData }: { a: Attivita; conData?: boolean }) {
  return (
    <span className="flex flex-wrap items-center gap-1.5">
      <Badge variant="outline" className={cn('border-transparent', classiTipoAttivita(a.tipo))}>{nomeTipo(a.tipo)}</Badge>
      {a.direzione && <Badge variant="secondary">{a.direzione}</Badge>}
      <span className="text-sm text-muted-foreground">{a.autore ?? 'sistema'}{conData && ` · ${dataOra(a.data)}`}</span>
      {a.allegati.length > 0 && (
        <span className="inline-flex items-center gap-0.5 text-sm text-muted-foreground" title={a.allegati.map(x => x.nomeFile).join(', ')}>
          <Paperclip className="size-3.5" aria-label="Allegati" />{a.allegati.length}
        </span>
      )}
    </span>
  )
}

const dimensione = (n: number) => (n < 1024 * 1024 ? `${Math.max(1, Math.ceil(n / 1024))} KB` : `${(n / 1024 / 1024).toFixed(1)} MB`)

/** PDF e immagini si aprono in una nuova scheda, il resto si scarica. */
async function apriAllegato(id: string, x: AllegatoAttivita) {
  const file = await apiBlob(`/incidenti/${id}/allegati/${x.id}`)
  if (/^(application\/pdf|image\/)/.test(x.mime ?? '')) { apriPdf(file, x.nomeFile); return }
  const url = URL.createObjectURL(file)
  Object.assign(document.createElement('a'), { href: url, download: x.nomeFile }).click()
  setTimeout(() => URL.revokeObjectURL(url), 60000)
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

export type Scrittura = ReturnType<typeof useMutation<unknown, Error, { path: string; body: unknown; method?: 'POST' | 'PUT' | 'DELETE' }>>

const IN_ATTESA_ATTIVAZIONE = 2
const METODI_DOPO_FIRMA = ['Bonifico', 'CartaLink'].map(v => ({ value: v, label: etichetta(v) }))

/** Apre il PDF del contratto compilato con i dati attuali, eventualmente con il testo modificato (non cambia lo stato). */
async function mostraContratto(id: string, ticket: string, corpo?: string) {
  apriPdf(await anteprimaContrattoRichiesta(id, corpo), `Modulo Ordine ${ticket} (anteprima).pdf`)
}

function InviaContratto({ id, ticket, preferenza, firmato, aperto, onChiudi, scrivi }: {
  id: string; ticket: string; preferenza: string | null; firmato: boolean; aperto: boolean; onChiudi: () => void; scrivi: Scrittura
}) {
  const [metodo, setMetodo] = useState<string | null>(null)
  // Testo modificato solo per questa richiesta: null = si usa il modello di Configurazione.
  const [corpo, setCorpo] = useState<string | null>(null)
  const [campi, setCampi] = useState<CampoEmail[]>([])
  const [attesa, setAttesa] = useState(false)
  const scelto = metodo ?? (preferenza === 'Carta' ? 'Carta' : 'Bonifico')
  const opzioni = [
    { value: 'Carta', label: 'Carta nella busta (pagamento insieme alla firma)' },
    { value: 'CartaLink', label: 'Carta con link di pagamento dopo la firma' },
    { value: 'Bonifico', label: 'Bonifico' },
  ]
  // Come nel modello: avviso subito, il Backend ricontrolla comunque.
  const mancanti = corpo === null ? [] : campi.filter(c => c.obbligatorio && !corpo.includes(`{{${c.chiave}}}`)).map(c => c.etichetta)

  function chiudi() {
    setMetodo(null)
    setCorpo(null)
    onChiudi()
  }

  async function conAttesa(azione: () => Promise<void>) {
    setAttesa(true)
    try { await azione() } catch (e) { toast.error(e instanceof Error ? e.message : 'Operazione non riuscita.') } finally { setAttesa(false) }
  }

  const modifica = () => conAttesa(async () => {
    const t = await testoContrattoRichiesta(id)
    setCampi(t.campi)
    setCorpo(t.corpo)
  })

  async function invia() {
    if (!scelto) return
    await scrivi.mutateAsync({ path: `/incidenti/${id}/contratto/invia`, body: { metodo: scelto, corpo } }).then(chiudi, () => {})
  }

  return (
    <Dialog open={aperto} onOpenChange={o => !o && chiudi()}>
      <DialogContent className={corpo === null ? 'sm:max-w-md' : 'sm:max-w-4xl'}>
        <DialogHeader>
          <DialogTitle>Invia il contratto per la firma</DialogTitle>
          <DialogDescription>
            Il cliente riceve il Modulo Ordine in PDF in una email di DocuSign da cui firmare (si può firmare anche dal sito); con pagamento con carta il pagamento avviene dentro la busta.
            Preferenza del cliente: {etichetta(preferenza)}.
          </DialogDescription>
        </DialogHeader>
        {firmato && (
          <Alert variant="destructive">
            <AlertDescription className="text-inherit">Il contratto è già firmato: il nuovo invio lo annulla e il cliente dovrà firmare di nuovo.</AlertDescription>
          </Alert>
        )}
        <Select items={opzioni} value={scelto} onValueChange={v => setMetodo(v)}>
          <SelectTrigger className="w-full" aria-label="Metodo di pagamento"><SelectValue placeholder="Metodo di pagamento" /></SelectTrigger>
          <SelectContent>{opzioni.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
        </Select>
        {corpo === null ? (
          <Button variant="link" className="h-auto w-fit p-0" disabled={attesa} onClick={modifica}>
            {attesa && <LoaderCircle className="animate-spin" />}Modifica il testo solo per questa richiesta
          </Button>
        ) : (
          <div className="min-w-0 space-y-2">
            <p className="text-sm text-muted-foreground">I campi mostrano i dati di questa richiesta (passa il mouse per vedere quale campo è). Le modifiche valgono solo per questo invio: il modello in Configurazione non cambia.</p>
            <Suspense fallback={<LoaderCircle className="mx-auto size-5 animate-spin text-muted-foreground" aria-label="Caricamento" />}>
              <div className="max-h-[50vh] overflow-y-auto"><EditorEmail value={corpo} onChange={setCorpo} campi={campi} conValori /></div>
            </Suspense>
            <div className="flex gap-2">
              <Button size="sm" variant="outline" disabled={attesa} onClick={() => conAttesa(() => mostraContratto(id, ticket, corpo))}>
                {attesa && <LoaderCircle className="animate-spin" />}Anteprima PDF
              </Button>
              <Button size="sm" variant="ghost" onClick={() => setCorpo(null)}>Torna al testo del modello</Button>
            </div>
            {mancanti.length > 0 && <Alert variant="destructive"><AlertDescription>Mancano campi obbligatori: {mancanti.join(', ')}.</AlertDescription></Alert>}
          </div>
        )}
        {scrivi.error && <Alert variant="destructive"><AlertDescription>{scrivi.error.message}</AlertDescription></Alert>}
        <DialogFooter>
          <Button variant="outline" onClick={chiudi}>Annulla</Button>
          <Button disabled={scrivi.isPending || !scelto || mancanti.length > 0} onClick={invia}>{scrivi.isPending && <LoaderCircle className="animate-spin" />}Invia</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** Azione che richiede un motivo scritto (segna pagato, respingi contabile, annulla): POST { ...corpo, motivo } su `path`. */
function DialogMotivo({ aperto, onChiudi, scrivi, path, corpo, titolo, descrizione, segnaposto, pulsante, pericolosa, maxLength }: {
  aperto: boolean; onChiudi: () => void; scrivi: Scrittura; path: string; corpo?: Record<string, unknown>
  titolo: string; descrizione: string; segnaposto: string; pulsante: string; pericolosa?: boolean; maxLength?: number
}) {
  const [motivo, setMotivo] = useState('')

  async function conferma() {
    if (!motivo.trim()) return
    await scrivi.mutateAsync({ path, body: { ...corpo, motivo } }).then(() => {
      setMotivo('')
      onChiudi()
    }, () => {})
  }

  return (
    <Dialog open={aperto} onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>{titolo}</DialogTitle>
          <DialogDescription>{descrizione}</DialogDescription>
        </DialogHeader>
        <Textarea value={motivo} onChange={e => setMotivo(e.target.value)} rows={3} placeholder={segnaposto} aria-label="Motivo" maxLength={maxLength} />
        {scrivi.error && <Alert variant="destructive"><AlertDescription>{scrivi.error.message}</AlertDescription></Alert>}
        <DialogFooter>
          <Button variant="outline" onClick={onChiudi}>Annulla</Button>
          <Button variant={pericolosa ? 'destructive' : 'default'} disabled={scrivi.isPending || !motivo.trim()} onClick={conferma}>{pulsante}</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** Aggiunge o toglie colleghi tra chi segue la pratica (permesso richieste.gestisci). */
function GestisciAssegnatari({ id, assegnatari, aperto, onChiudi, scrivi }: {
  id: string; assegnatari: Assegnatario[]; aperto: boolean; onChiudi: () => void; scrivi: Scrittura
}) {
  const staff = useQuery({ queryKey: ['staff'], queryFn: () => api<Assegnatario[]>('/incidenti/staff'), enabled: aperto })
  const [nuovo, setNuovo] = useState<string | null>(null)
  const presenti = new Set(assegnatari.map(a => a.account.toUpperCase()))
  const opzioni = (staff.data ?? []).filter(s => !presenti.has(s.account.toUpperCase())).map(s => ({ value: s.account, label: s.nome }))

  return (
    <Dialog open={aperto} onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Assegnatari</DialogTitle>
          <DialogDescription>Chi segue la pratica. Ogni aggiunta e rimozione viene registrata in timeline.</DialogDescription>
        </DialogHeader>
        {assegnatari.length ? (
          <ul className="divide-y rounded-md border">
            {assegnatari.map(a => (
              <li key={a.account} className="flex items-center justify-between gap-2 px-3 py-2 text-sm">
                <span className="min-w-0 wrap-anywhere">{a.nome}</span>
                <Button size="sm" variant="ghost" aria-label={`Rimuovi ${a.nome}`} disabled={scrivi.isPending}
                  onClick={() => scrivi.mutate({ path: `/incidenti/${id}/assegnatari?account=${encodeURIComponent(a.account)}`, body: null, method: 'DELETE' })}>Rimuovi</Button>
              </li>
            ))}
          </ul>
        ) : <p className="text-sm text-muted-foreground">Nessuno segue la pratica.</p>}
        <div className="flex gap-2">
          <Select items={opzioni} value={nuovo} onValueChange={v => setNuovo(v)}>
            <SelectTrigger className="min-w-0 flex-1" aria-label="Collega da aggiungere"><SelectValue placeholder="Collega da aggiungere" /></SelectTrigger>
            <SelectContent>{opzioni.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
          </Select>
          <Button disabled={scrivi.isPending || nuovo === null}
            onClick={() => nuovo && scrivi.mutateAsync({ path: `/incidenti/${id}/assegnatari`, body: { account: nuovo } }).then(() => setNuovo(null), () => {})}>Aggiungi</Button>
        </div>
        {scrivi.error && <Alert variant="destructive"><AlertDescription>{scrivi.error.message}</AlertDescription></Alert>}
        <DialogFooter>
          <Button variant="outline" onClick={onChiudi}>Chiudi</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** senzaAnnullata: c'è già l'azione "Annulla richiesta", la forzatura verso Annullata sarebbe un doppione. */
function ForzaStato({ id, statoAttuale, senzaAnnullata, aperto, onChiudi, scrivi }: {
  id: string; statoAttuale: number; senzaAnnullata: boolean; aperto: boolean; onChiudi: () => void; scrivi: Scrittura
}) {
  const stati = useQuery({ queryKey: ['stati'], queryFn: () => api<Stato[]>('/incidenti/stati'), staleTime: Infinity, enabled: aperto })
  const [statoId, setStatoId] = useState<number | null>(null)
  const [motivo, setMotivo] = useState('')
  const opzioni = (stati.data ?? []).filter(s => s.id !== statoAttuale && !(senzaAnnullata && s.codice === 'Annullata')).map(s => ({ value: s.id, label: s.nome }))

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
