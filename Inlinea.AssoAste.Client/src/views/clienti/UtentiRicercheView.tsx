import { useEffect, useMemo, useState, type ReactNode } from 'react'
import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { getRouteApi } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { Bell, BellOff, CalendarDays, ExternalLink, Eye, KeyRound, List, LoaderCircle, Mail, Phone, Play, Search, User, X } from 'lucide-react'
import { toast } from 'sonner'
import { api, type Annuncio, type ElencoUtentiRicerche, type RicercaSalvata, type SchedaUtente, type Simulazione, type UtenteRicerche } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Slider } from '@/components/ui/slider'
import { DataTable } from '@/components/DataTable'
import { IntestazioneOrdinabile } from '@/components/IntestazioneOrdinabile'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Paginazione } from '@/components/Paginazione'
import { data, euro } from '@/lib/formato'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { usePermessi } from '@/lib/auth'
import { cn } from '@/lib/utils'

export type RicercaUtenti = {
  page?: number; pageSize?: number; q?: string; comune?: string; tipologia?: number; prezzoMin?: number; prezzoMax?: number; sort?: string
}

const route = getRouteApi('/clienti/utenti-ricerche')
const DIMENSIONI = [25, 50, 100]
const MAX = 500000

// shortcut: tipologie fisse (idCategoriaBene di Scripts/preferenze.js), nessun endpoint di elenco; aggiornare a mano se cambiano.
const opzTipologie = [
  { id: 18, nome: 'Appartamento' }, { id: 114, nome: 'Villa' }, { id: 92, nome: 'Negozio' }, { id: 112, nome: 'Ufficio' },
  { id: 82, nome: 'Magazzino' }, { id: 56, nome: 'Garage o autorimessa' }, { id: 100, nome: 'Posto auto' }, { id: 108, nome: 'Terreno' },
]
const nomeTipologia = (id: number) => opzTipologie.find(t => t.id === id)?.nome ?? String(id)
const opzioniTipologia = [{ value: null as number | null, label: 'Tutte le tipologie' }, ...opzTipologie.map(t => ({ value: t.id as number | null, label: t.nome }))]

const val = (s: string | null | undefined) => s || '—'
const lottoDi = (a: Annuncio) => a.lotto || ([a.tribunale, a.numeroProcedura && a.annoProcedura ? `${a.numeroProcedura}/${a.annoProcedura}` : null].filter(Boolean).join(' · ') || '—')

const features = tableFeatures({})
const col = createColumnHelper<typeof features, UtenteRicerche>()
const NESSUNO: UtenteRicerche[] = []

/** Intestazione ordinabile: legge e scrive il sort nell'URL della rotta (senza sort il Backend usa -ultimaVisualizzazione). */
function Ordina({ campo, etichetta }: { campo: string; etichetta: string }) {
  const { sort } = route.useSearch()
  const navigate = route.useNavigate()
  return <IntestazioneOrdinabile campo={campo} etichetta={etichetta} sort={sort} predefinito="-ultimaVisualizzazione" onSort={s => navigate({ search: p => ({ ...p, sort: s, page: undefined }), replace: true })} />
}

export function UtentiRicercheView() {
  const ricerca = route.useSearch()
  const navigate = route.useNavigate()
  const pagina = ricerca.page ?? 1
  const perPagina = DIMENSIONI.includes(ricerca.pageSize ?? 0) ? ricerca.pageSize! : 25
  const aggiorna = (cambi: RicercaUtenti) => navigate({ search: p => ({ ...p, page: undefined, ...cambi }), replace: true })

  // shortcut: il Backend accetta UN comune (uguaglianza esatta) e UNA tipologia: niente selezione multipla, comune in campo libero.
  const [q, setQ] = useState(ricerca.q ?? '')
  const [comune, setComune] = useState(ricerca.comune ?? '')
  const [prezzo, setPrezzo] = useState<number[]>([ricerca.prezzoMin ?? 0, ricerca.prezzoMax ?? MAX])
  // avanti/indietro del browser: se l'URL cambia e non corrisponde ai campi, i campi si riallineano (stato aggiornato durante il render).
  // Il confronto è sul valore normalizzato, così il testo che si sta scrivendo non viene toccato quando l'URL lo raggiunge.
  const [urlVisto, setUrlVisto] = useState(ricerca)
  if (urlVisto !== ricerca) {
    setUrlVisto(ricerca)
    if ((q.trim() || undefined) !== ricerca.q) setQ(ricerca.q ?? '')
    if ((comune.trim() || undefined) !== ricerca.comune) setComune(ricerca.comune ?? '')
    const daUrl = [ricerca.prezzoMin ?? 0, ricerca.prezzoMax ?? MAX]
    if (prezzo[0] !== daUrl[0] || prezzo[1] !== daUrl[1]) setPrezzo(daUrl)
  }
  // i campi di testo aggiornano l'URL dopo 300 ms: evita una chiamata per ogni tasto
  useEffect(() => {
    const t = setTimeout(() => {
      const nq = q.trim() || undefined, nc = comune.trim() || undefined
      if (nq !== ricerca.q || nc !== ricerca.comune) void aggiorna({ q: nq, comune: nc })
    }, 300)
    return () => clearTimeout(t)
  }, [q, comune]) // eslint-disable-line react-hooks/exhaustive-deps -- solo al cambio dei testi

  const applicaPrezzo = (v: number[]) => aggiorna({ prezzoMin: v[0] > 0 ? v[0] : undefined, prezzoMax: v[1] < MAX ? v[1] : undefined })
  const prezzoAttivo = (ricerca.prezzoMin ?? 0) > 0 || (ricerca.prezzoMax ?? MAX) < MAX
  const filtriAttivi = !!(ricerca.q || ricerca.comune || ricerca.tipologia != null || prezzoAttivo)
  function azzera() {
    setQ('')
    setComune('')
    setPrezzo([0, MAX])
    void aggiorna({ q: undefined, comune: undefined, tipologia: undefined, prezzoMin: undefined, prezzoMax: undefined })
  }

  const elenco = useQuery({
    queryKey: ['utenti-ricerche', { ...ricerca, pagina, perPagina }],
    queryFn: () => {
      const p = new URLSearchParams({ page: String(pagina), pageSize: String(perPagina) })
      if (ricerca.q) p.set('q', ricerca.q)
      if (ricerca.comune) p.set('comune', ricerca.comune)
      if (ricerca.tipologia != null) p.set('tipologia', String(ricerca.tipologia))
      if (ricerca.prezzoMin) p.set('prezzoMin', String(ricerca.prezzoMin))
      if (ricerca.prezzoMax != null && ricerca.prezzoMax < MAX) p.set('prezzoMax', String(ricerca.prezzoMax))
      if (ricerca.sort) p.set('sort', ricerca.sort)
      return api<ElencoUtentiRicerche>(`/api/ricerche-salvate/utenti?${p}`)
    },
    placeholderData: keepPreviousData,
  })

  const [selezionato, setSelezionato] = useState<{ utente: UtenteRicerche; tab: string } | null>(null)
  const can = usePermessi()
  const puoReset = can('clienti.modifica')
  const [daResettare, setDaResettare] = useState<UtenteRicerche | null>(null)
  const reset = useMutation({
    mutationFn: (u: UtenteRicerche) => api<void>(`/api/ricerche-salvate/utenti/${u.idAnagrafica}/reset-password`, { method: 'POST' }),
    // Il Backend non dice se l'email è partita davvero (limite di invii per indirizzo): il testo lo prevede.
    onSuccess: (_, u) => { setDaResettare(null); toast.success(`Email per reimpostare la password inviata a ${u.email}. Se non arriva entro qualche minuto, riprova più tardi.`) },
    onError: e => toast.error(e.message),
  })
  const colonne = useMemo(() => col.columns([
    col.accessor('cognome', { header: () => <Ordina campo="cognome" etichetta="Cognome" /> }),
    col.accessor('nome', { header: 'Nome', cell: c => val(c.getValue()) }),
    col.accessor('email', {
      header: 'Email',
      cell: c => <a className="underline" href={`mailto:${encodeURIComponent(c.getValue() ?? '')}`} onClick={e => e.stopPropagation()}>{c.getValue()}</a>,
    }),
    col.accessor('telefono', {
      header: 'Telefono',
      cell: c => (c.getValue() ? <a className="underline" href={`tel:${c.getValue()}`} onClick={e => e.stopPropagation()}>{c.getValue()}</a> : '—'),
    }),
    col.accessor('attivo', {
      header: 'Stato',
      cell: c => (c.getValue() ? <Badge variant="outline">Attivo</Badge> : <Badge variant="secondary">Non attivato</Badge>),
    }),
    // il conteggio ignora i filtri attivi (comportamento del Backend)
    col.accessor('numeroRicerche', { header: () => <Ordina campo="numeroRicerche" etichetta="Ricerche totali" />, cell: c => <Badge variant="secondary">{c.getValue()}</Badge> }),
    col.accessor('ultimaVisualizzazione', { header: () => <Ordina campo="ultimaVisualizzazione" etichetta="Ultima visualizzazione" />, cell: c => data(c.getValue()) }),
    col.display({
      id: 'azioni',
      header: () => <span className="sr-only">Azioni</span>,
      cell: c => (
        <div className="flex justify-end gap-1">
          <BottoneIcona etichetta="Scheda cliente" onClick={() => setSelezionato({ utente: c.row.original, tab: 'anagrafica' })}><User /></BottoneIcona>
          <BottoneIcona etichetta={c.row.original.numeroRicerche > 0 ? 'Ricerche salvate' : 'Nessuna ricerca salvata'} disabled={c.row.original.numeroRicerche === 0}
            onClick={() => setSelezionato({ utente: c.row.original, tab: 'ricerche' })}><List /></BottoneIcona>
          {puoReset && c.row.original.email?.trim() && (
            <BottoneIcona etichetta="Invia reset password" onClick={() => setDaResettare(c.row.original)}><KeyRound /></BottoneIcona>
          )}
        </div>
      ),
    }),
  ]), [puoReset])
  const table = useTable({ features, columns: colonne, data: elenco.data?.items ?? NESSUNO })
  const totale = elenco.data?.total ?? 0

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">Utenti registrati</h1>

      <Card>
        <CardContent className="space-y-3">
          <div className="flex flex-wrap items-end gap-3">
            <div className="relative min-w-72 flex-1">
              <Search className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input value={q} onChange={e => setQ(e.target.value)} placeholder="Cerca utente: nome, cognome, email, telefono" className="pl-8" aria-label="Cerca utente" />
            </div>
            <Input value={comune} onChange={e => setComune(e.target.value)} placeholder="Comune (nome esatto)" className="w-52" aria-label="Comune" />
            <Select items={opzioniTipologia} value={ricerca.tipologia ?? null} onValueChange={v => aggiorna({ tipologia: v ?? undefined })}>
              <SelectTrigger className="w-52" aria-label="Tipologia"><SelectValue /></SelectTrigger>
              <SelectContent>{opzioniTipologia.map(o => <SelectItem key={o.value ?? 'tutte'} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
            </Select>
            <div className="w-60 space-y-2 px-2">
              <div className="text-sm text-muted-foreground">Prezzo: {euro(prezzo[0])} – {euro(prezzo[1])}</div>
              <Slider
                value={prezzo} min={0} max={MAX} step={10000} aria-label="Prezzo"
                onValueChange={v => setPrezzo(v as number[])} onValueCommitted={v => applicaPrezzo(v as number[])}
              />
            </div>
            <Button variant="ghost" onClick={azzera}>Azzera</Button>
          </div>
          {filtriAttivi && (
            <div className="flex flex-wrap gap-2">
              {ricerca.q && <Filtro onRimuovi={() => { setQ(''); void aggiorna({ q: undefined }) }}>Utente: {ricerca.q}</Filtro>}
              {ricerca.comune && <Filtro onRimuovi={() => { setComune(''); void aggiorna({ comune: undefined }) }}>Comune: {ricerca.comune}</Filtro>}
              {ricerca.tipologia != null && <Filtro onRimuovi={() => aggiorna({ tipologia: undefined })}>Tipologia: {nomeTipologia(ricerca.tipologia)}</Filtro>}
              {prezzoAttivo && (
                <Filtro onRimuovi={() => { setPrezzo([0, MAX]); void aggiorna({ prezzoMin: undefined, prezzoMax: undefined }) }}>
                  Prezzo: {euro(ricerca.prezzoMin ?? 0)} – {euro(ricerca.prezzoMax ?? MAX)}
                </Filtro>
              )}
            </div>
          )}
        </CardContent>
      </Card>

      {elenco.isError && <Alert variant="destructive"><AlertDescription>{elenco.error.message}</AlertDescription></Alert>}

      <Card>
        <CardHeader><CardTitle>{totale} utenti</CardTitle></CardHeader>
        <CardContent className="space-y-4">
          <DataTable
            table={table} caricamento={elenco.isPending} righeScheletro={8} vuoto="Nessun utente corrisponde ai filtri." className="rounded-lg border"
            inAggiornamento={elenco.isFetching && elenco.isPlaceholderData}
            onRiga={utente => setSelezionato({ utente, tab: 'anagrafica' })}
          />
          <Paginazione
            totale={totale} pagina={pagina} perPagina={perPagina} dimensioni={DIMENSIONI}
            onPagina={page => aggiorna({ page })} onPerPagina={pageSize => aggiorna({ pageSize })}
          />
        </CardContent>
      </Card>

      <SchedaUtenteSheet selezionato={selezionato} onChiudi={() => setSelezionato(null)} onTab={tab => setSelezionato(s => s && { ...s, tab })} />

      <Dialog open={daResettare != null} onOpenChange={aperto => { if (!aperto && !reset.isPending) setDaResettare(null) }}>
        <DialogContent>
          <DialogHeader><DialogTitle>Invia reset password</DialogTitle></DialogHeader>
          <p className="text-sm">
            Inviare a <strong>{daResettare?.email}</strong> l'email per reimpostare la password? Il link vale un'ora; usandolo il cliente
            sceglie una nuova password e, se l'account non era attivato, lo attiva.
          </p>
          <DialogFooter>
            <Button variant="outline" onClick={() => setDaResettare(null)} disabled={reset.isPending}>Annulla</Button>
            <Button onClick={() => daResettare && reset.mutate(daResettare)} disabled={reset.isPending}>
              {reset.isPending && <LoaderCircle className="animate-spin" />} Invia email
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}

function BottoneIcona({ etichetta, onClick, disabled, children }: { etichetta: string; onClick: () => void; disabled?: boolean; children: ReactNode }) {
  return (
    <Tooltip>
      <TooltipTrigger render={<Button variant="outline" size="icon-sm" aria-label={etichetta} disabled={disabled} onClick={e => { e.stopPropagation(); onClick() }} />}>{children}</TooltipTrigger>
      <TooltipContent>{etichetta}</TooltipContent>
    </Tooltip>
  )
}

function Filtro({ onRimuovi, children }: { onRimuovi: () => void; children: ReactNode }) {
  return (
    <Badge variant="secondary" className="gap-1 pr-1">
      {children}
      <button type="button" aria-label="Rimuovi filtro" className="rounded-sm p-0.5 hover:bg-foreground/10" onClick={onRimuovi}><X className="size-3" /></button>
    </Badge>
  )
}

/**
 * Come il pulsante dei risultati sul sito (risultati.js apriLink): URL della scheda su astegiudiziarie.it dall'idAnnuncio del link,
 * altrimenti il link di OpenCluster. La scheda si apre subito (vuota) per non farla bloccare dal browser dopo l'attesa.
 */
async function apriAnnuncio(a: Annuncio) {
  if (!a.link) return
  const finestra = window.open('', '_blank')
  if (finestra) finestra.opener = null
  let url = a.link
  try {
    const id = new URL(a.link).searchParams.get('idAnnuncio') ?? (a.id != null ? String(a.id) : null)
    if (id) url = (await api<{ url: string | null }>(`/api/ricerche-salvate/url-annuncio?id=${encodeURIComponent(id)}`)).url ?? a.link
  } catch { /* si apre il link di OpenCluster */ }
  if (finestra) finestra.location.href = url
  else window.open(url, '_blank', 'noopener,noreferrer')
}

const iniziali =(nome?: string | null, cognome?: string | null) =>
  ((nome?.[0] ?? '') + (cognome?.[0] ?? '')).toUpperCase() || '?'

function Sezione({ titolo, children }: { titolo: string; children: ReactNode }) {
  return (
    <section className="rounded-lg border">
      <h3 className="border-b bg-muted/40 px-3 py-2 text-xs font-semibold tracking-wide text-muted-foreground uppercase">{titolo}</h3>
      <div className="space-y-2.5 p-3 text-sm">{children}</div>
    </section>
  )
}

function Dato({ label, children }: { label: string; children: ReactNode }) {
  return <div className="min-w-0"><div className="text-xs text-muted-foreground">{label}</div><div className="wrap-anywhere">{children}</div></div>
}

function RigaIcona({ icona, label, children }: { icona: ReactNode; label: string; children: ReactNode }) {
  return (
    <div className="flex items-center gap-2.5">
      <span className="text-muted-foreground [&_svg]:size-4" title={label}>{icona}</span>
      <span className="sr-only">{label}: </span>
      <span className="min-w-0 wrap-anywhere">{children ?? <span className="text-muted-foreground">—</span>}</span>
    </div>
  )
}

/** Drawer con anagrafica e ricerche salvate di un utente del sito; usato anche dalla scheda cliente. */
export function SchedaUtenteSheet({ selezionato, onChiudi, onTab }: {
  selezionato: { utente: Pick<UtenteRicerche, 'idAnagrafica' | 'nome' | 'cognome' | 'email'>; tab: string } | null; onChiudi: () => void; onTab: (tab: string) => void
}) {
  const can = usePermessi()
  const id = selezionato?.utente.idAnagrafica
  const scheda = useQuery({ queryKey: ['utente-ricerche', id], queryFn: () => api<SchedaUtente>(`/api/ricerche-salvate/utenti/${id}`), enabled: id != null })
  const [filtro, setFiltro] = useState('')
  const [simRicerca, setSimRicerca] = useState<RicercaSalvata | null>(null)
  // POST ma in sola lettura: 404 / 422 / 502 arrivano con un messaggio già in italiano dal Backend
  const sim = useMutation({ mutationFn: (r: RicercaSalvata) => api<Simulazione>(`/api/ricerche-salvate/${r.id}/simula`, { method: 'POST' }) })
  function simula(r: RicercaSalvata) {
    setSimRicerca(r)
    sim.mutate(r)
  }
  const motivoNoSimula = (r: RicercaSalvata) =>
    !can('ricerche.simula') ? 'Non hai il permesso di simulare le ricerche.' : r.parametri === null ? 'Parametri non leggibili: la ricerca non è simulabile.' : ''

  const u = selezionato?.utente
  const s = scheda.data
  const nome = u ? `${u.nome ?? ''} ${u.cognome ?? ''}`.trim() : ''
  const f = filtro.trim().toLowerCase()
  // filtro su descrizione e valori dei parametri (es. un comune o una tipologia)
  const ricerche = (s?.ricerche ?? []).filter(r => !f || [r.descrizione, ...(r.parametri ?? []).map(p => p.valore)].some(x => x?.toLowerCase().includes(f)))

  const pulsanteSimula = (r: RicercaSalvata) => motivoNoSimula(r)
    ? (
      <Tooltip>
        {/* span: un pulsante disabilitato non riceve il passaggio del mouse */}
        <TooltipTrigger render={<span className="inline-block" tabIndex={0} />}>
          <Button size="sm" variant="outline" disabled><Play />Simula</Button>
        </TooltipTrigger>
        <TooltipContent>{motivoNoSimula(r)}</TooltipContent>
      </Tooltip>
    )
    : <Button size="sm" variant="outline" onClick={() => simula(r)}><Play />Simula</Button>

  return (
    <>
      <Sheet open={!!selezionato} onOpenChange={o => { if (!o) { onChiudi(); setFiltro('') } }}>
        <SheetContent side="right" className="w-full gap-0 data-[side=right]:sm:max-w-160">
          <SheetHeader className="border-b bg-muted/60">
            <div className="flex items-center gap-3 pr-8">
              <Avatar className="size-11"><AvatarFallback className="bg-primary/10 font-semibold text-primary">{iniziali(u?.nome, u?.cognome)}</AvatarFallback></Avatar>
              <div className="min-w-0">
                <SheetTitle className="truncate text-lg">{nome || '—'}</SheetTitle>
                <SheetDescription className="truncate">{s?.email ?? u?.email ?? ''}</SheetDescription>
              </div>
              {s && (
                <Badge className={cn('ml-auto shrink-0 border-transparent', s.attivo ? 'bg-emerald-100 text-emerald-900 dark:bg-emerald-500/15 dark:text-emerald-300' : 'bg-muted text-muted-foreground')}>
                  {s.attivo ? 'Attivo' : 'Non attivo'}
                </Badge>
              )}
            </div>
          </SheetHeader>
          <div className="flex-1 overflow-auto p-4">
            {scheda.isFetching && !s && <LoaderCircle className="mx-auto mt-8 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />}
            {scheda.isError && <Alert variant="destructive"><AlertDescription>{scheda.error.message}</AlertDescription></Alert>}
            {s && selezionato && (
              <Tabs value={selezionato.tab} onValueChange={v => onTab(String(v))}>
                <TabsList className="w-full">
                  <TabsTrigger value="anagrafica"><User />Anagrafica</TabsTrigger>
                  <TabsTrigger value="ricerche"><List />Ricerche salvate <Badge variant="secondary" className="ml-1">{s.ricerche.length}</Badge></TabsTrigger>
                </TabsList>

                <TabsContent value="anagrafica" className="space-y-4 pt-4">
                  <Sezione titolo="Contatti">
                    <RigaIcona icona={<Mail />} label="Email">
                      {s.email ? <a className="hover:underline" href={`mailto:${encodeURIComponent(s.email)}`}>{s.email}</a> : null}
                    </RigaIcona>
                    <RigaIcona icona={<Phone />} label="Telefono">
                      {s.telefono ? <a className="hover:underline" href={`tel:${s.telefono}`}>{s.telefono}</a> : null}
                    </RigaIcona>
                  </Sezione>
                  <Sezione titolo="Dati personali">
                    <div className="grid gap-3 sm:grid-cols-2">
                      <Dato label="Nome">{val(s.nome)}</Dato>
                      <Dato label="Cognome">{val(s.cognome)}</Dato>
                      <Dato label="Codice fiscale"><span className="font-mono">{val(s.codiceFiscale)}</span></Dato>
                    </div>
                  </Sezione>
                  <Sezione titolo="Account sul sito">
                    <div className="grid gap-3 sm:grid-cols-2">
                      <Dato label="Username">{val(s.username)}</Dato>
                      <Dato label="Registrato il">{data(s.dataCreazione)}</Dato>
                    </div>
                  </Sezione>
                </TabsContent>

                <TabsContent value="ricerche" className="space-y-3 pt-4">
                  {s.ricerche.length > 3 && (
                    <div className="relative">
                      <Search className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
                      <Input value={filtro} onChange={e => setFiltro(e.target.value)} placeholder="Filtra per descrizione, comune, tipologia…" className="pl-8" aria-label="Filtra ricerche" />
                    </div>
                  )}
                  {s.ricerche.length === 0 && <p className="py-6 text-center text-muted-foreground">Nessuna ricerca salvata.</p>}
                  {s.ricerche.length > 0 && ricerche.length === 0 && <p className="py-6 text-center text-muted-foreground">Nessuna ricerca corrisponde al filtro.</p>}
                  {ricerche.map(r => (
                    <div key={r.id} className="rounded-lg border bg-card">
                      <div className="flex items-start justify-between gap-3 border-b bg-muted/40 px-3 py-2.5">
                        <div className="min-w-0">
                          <div className="font-medium wrap-anywhere">{r.descrizione || `Ricerca #${r.id}`}</div>
                          <div className="mt-0.5 flex flex-wrap items-center gap-x-3 gap-y-0.5 text-xs text-muted-foreground">
                            <span className="inline-flex items-center gap-1"><CalendarDays className="size-3.5" />Salvata il {data(r.dataInserimento)}</span>
                            <span className="inline-flex items-center gap-1"><Eye className="size-3.5" />Vista il {data(r.ultimaVisualizzazione)}</span>
                            <span className={cn('inline-flex items-center gap-1', r.notificheMail && 'text-emerald-700 dark:text-emerald-400')}>
                              {r.notificheMail ? <Bell className="size-3.5" /> : <BellOff className="size-3.5" />}
                              {r.notificheMail ? 'Notifiche attive' : 'Notifiche spente'}
                            </span>
                          </div>
                        </div>
                        <div className="shrink-0">{pulsanteSimula(r)}</div>
                      </div>
                      <div className="px-3 py-2.5">
                        {r.parametri === null && <p className="text-sm text-muted-foreground">Parametri non leggibili.</p>}
                        {r.parametri?.length === 0 && <p className="text-sm text-muted-foreground">Nessun filtro: tutti gli annunci.</p>}
                        {!!r.parametri?.length && (
                          <div className="flex flex-wrap gap-1.5">
                            {r.parametri.map((p, i) => (
                              <span key={i} className="inline-flex max-w-full items-baseline gap-1 rounded-md bg-muted px-2 py-0.5 text-xs">
                                <span className="text-muted-foreground">{p.etichetta}:</span>
                                <span className="font-medium wrap-anywhere">{p.valore}</span>
                              </span>
                            ))}
                          </div>
                        )}
                      </div>
                    </div>
                  ))}
                </TabsContent>
              </Tabs>
            )}
          </div>
        </SheetContent>
      </Sheet>

      <Dialog open={!!simRicerca} onOpenChange={o => !o && setSimRicerca(null)}>
        <DialogContent className="sm:max-w-4xl">
          <DialogHeader><DialogTitle>Simulazione: {simRicerca?.descrizione ?? ''}</DialogTitle></DialogHeader>
          <div className="min-h-20">
            {sim.isPending && <LoaderCircle className="mx-auto mt-6 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />}
            {sim.isError && <Alert variant="destructive"><AlertDescription>{sim.error.message}</AlertDescription></Alert>}
            {sim.data && !sim.isPending && (
              <div className="space-y-3">
                <p>
                  <strong>{sim.data.total}</strong> annunci trovati
                  {sim.data.total > sim.data.rows.length && <> (mostrati i primi {sim.data.rows.length})</>}.
                </p>
                <div className="max-h-105 overflow-auto rounded-lg border">
                  <Table>
                    <TableHeader>
                      <TableRow>
                        <TableHead>Lotto</TableHead><TableHead>Tipologia</TableHead><TableHead>Comune</TableHead>
                        <TableHead className="text-right">Prezzo base</TableHead><TableHead>Data vendita</TableHead><TableHead><span className="sr-only">Apri</span></TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {sim.data.rows.length === 0 && <TableRow><TableCell colSpan={6} className="text-center text-muted-foreground">Nessun annuncio.</TableCell></TableRow>}
                      {sim.data.rows.map((a, i) => (
                        <TableRow key={a.id ?? i}>
                          <TableCell className="whitespace-normal">{lottoDi(a)}</TableCell><TableCell>{val(a.tipologiaBene)}</TableCell><TableCell>{val(a.comune)}</TableCell>
                          <TableCell className="text-right">{euro(a.prezzoBase)}</TableCell><TableCell>{data(a.dataVendita)}</TableCell>
                          <TableCell className="text-right">
                            {a.link && (
                              <Button size="icon-sm" variant="ghost" aria-label="Apri l'annuncio su astegiudiziarie.it" title="Apri l'annuncio su astegiudiziarie.it" onClick={() => apriAnnuncio(a)}>
                                <ExternalLink />
                              </Button>
                            )}
                          </TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </div>
              </div>
            )}
          </div>
          <DialogFooter>
            {simRicerca && <Button variant="outline" disabled={sim.isPending} onClick={() => sim.mutate(simRicerca)}>Rilancia</Button>}
            <Button onClick={() => setSimRicerca(null)}>Chiudi</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  )
}
