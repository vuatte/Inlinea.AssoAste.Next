import { useEffect, useMemo, useState } from 'react'
import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { getRouteApi } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { ArrowDown, ArrowUp, ArrowUpDown, ChevronDown, ChevronLeft, ChevronRight, List, LoaderCircle, Play, Search, User, X } from 'lucide-react'
import { api, type Annuncio, type ElencoUtentiRicerche, type RicercaSalvata, type SchedaUtente, type Simulazione, type UtenteRicerche } from '@/api'
import { Campo } from '@/components/Scheda'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from '@/components/ui/collapsible'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Sheet, SheetContent, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Skeleton } from '@/components/ui/skeleton'
import { Slider } from '@/components/ui/slider'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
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

const data = (s: string | null) => (s ? new Date(s).toLocaleDateString('it-IT') : '—')
const euro = (n: number | null | undefined) => (n === null || n === undefined ? '—' : n.toLocaleString('it-IT', { style: 'currency', currency: 'EUR' }))
const val = (s: string | null | undefined) => s || '—'
const lottoDi = (a: Annuncio) => a.lotto || ([a.tribunale, a.numeroProcedura && a.annoProcedura ? `${a.numeroProcedura}/${a.annoProcedura}` : null].filter(Boolean).join(' · ') || '—')

const features = tableFeatures({})
const col = createColumnHelper<typeof features, UtenteRicerche>()
const NESSUNO: UtenteRicerche[] = []

/** Intestazione ordinabile lato server; senza ordinamento esplicito il Backend usa -ultimaVisualizzazione. */
function Ordina({ campo, etichetta }: { campo: string; etichetta: string }) {
  const { sort } = route.useSearch()
  const navigate = route.useNavigate()
  const attuale = sort ?? '-ultimaVisualizzazione'
  const verso = attuale === campo ? 'asc' : attuale === `-${campo}` ? 'desc' : null
  // ciclo come el-table: crescente → decrescente → nessuno (predefinito)
  const prossimo = verso === null ? campo : verso === 'asc' ? `-${campo}` : undefined
  const Icona = verso === 'asc' ? ArrowUp : verso === 'desc' ? ArrowDown : ArrowUpDown
  return (
    <button
      type="button" className="inline-flex items-center gap-1 hover:text-foreground"
      aria-sort={verso === 'asc' ? 'ascending' : verso === 'desc' ? 'descending' : 'none'}
      onClick={() => navigate({ search: p => ({ ...p, sort: prossimo, page: undefined }), replace: true })}
    >
      {etichetta}<Icona className={cn('size-3.5', !verso && 'opacity-40')} />
    </button>
  )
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
    // il conteggio ignora i filtri attivi (comportamento del Backend)
    col.accessor('numeroRicerche', { header: () => <Ordina campo="numeroRicerche" etichetta="Ricerche totali" />, cell: c => <Badge variant="secondary">{c.getValue()}</Badge> }),
    col.accessor('ultimaVisualizzazione', { header: () => <Ordina campo="ultimaVisualizzazione" etichetta="Ultima visualizzazione" />, cell: c => data(c.getValue()) }),
    col.display({
      id: 'azioni',
      header: () => <span className="sr-only">Azioni</span>,
      cell: c => (
        <div className="flex justify-end gap-1">
          <BottoneIcona etichetta="Scheda cliente" onClick={() => setSelezionato({ utente: c.row.original, tab: 'anagrafica' })}><User /></BottoneIcona>
          <BottoneIcona etichetta="Ricerche salvate" onClick={() => setSelezionato({ utente: c.row.original, tab: 'ricerche' })}><List /></BottoneIcona>
        </div>
      ),
    }),
  ]), [])
  const table = useTable({ features, columns: colonne, data: elenco.data?.items ?? NESSUNO })
  const totale = elenco.data?.total ?? 0
  const pagine = Math.max(1, Math.ceil(totale / perPagina))

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">Utenti con ricerche salvate</h1>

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
          <div className={cn('rounded-lg border transition-opacity', elenco.isFetching && elenco.isPlaceholderData && 'opacity-60')}>
            <Table>
              <TableHeader>
                {table.getHeaderGroups().map(g => (
                  <TableRow key={g.id}>{g.headers.map(h => <TableHead key={h.id}><table.FlexRender header={h} /></TableHead>)}</TableRow>
                ))}
              </TableHeader>
              <TableBody>
                {elenco.isPending
                  ? Array.from({ length: 8 }, (_, i) => <TableRow key={i}><TableCell colSpan={colonne.length}><Skeleton className="h-5 w-full" /></TableCell></TableRow>)
                  : table.getRowModel().rows.length === 0
                    ? <TableRow><TableCell colSpan={colonne.length} className="h-24 text-center text-muted-foreground">Nessun utente corrisponde ai filtri.</TableCell></TableRow>
                    : table.getRowModel().rows.map(r => (
                      <TableRow key={r.original.idAnagrafica} className="cursor-pointer" onClick={() => setSelezionato({ utente: r.original, tab: 'anagrafica' })}>
                        {r.getAllCells().map(c => <TableCell key={c.id} className="whitespace-normal"><table.FlexRender cell={c} /></TableCell>)}
                      </TableRow>
                    ))}
              </TableBody>
            </Table>
          </div>

          <div className="flex flex-wrap items-center justify-end gap-3 text-sm">
            <Select items={DIMENSIONI.map(n => ({ value: n, label: `${n} per pagina` }))} value={perPagina} onValueChange={v => aggiorna({ pageSize: v ?? undefined })}>
              <SelectTrigger className="w-36" aria-label="Righe per pagina"><SelectValue /></SelectTrigger>
              <SelectContent>{DIMENSIONI.map(n => <SelectItem key={n} value={n}>{n} per pagina</SelectItem>)}</SelectContent>
            </Select>
            <span>Pagina {pagina} di {pagine}</span>
            <Button variant="outline" size="icon" aria-label="Pagina precedente" disabled={pagina <= 1} onClick={() => aggiorna({ page: pagina - 1 })}><ChevronLeft /></Button>
            <Button variant="outline" size="icon" aria-label="Pagina successiva" disabled={pagina >= pagine} onClick={() => aggiorna({ page: pagina + 1 })}><ChevronRight /></Button>
          </div>
        </CardContent>
      </Card>

      <SchedaUtenteSheet selezionato={selezionato} onChiudi={() => setSelezionato(null)} onTab={tab => setSelezionato(s => s && { ...s, tab })} />
    </div>
  )
}

function BottoneIcona({ etichetta, onClick, children }: { etichetta: string; onClick: () => void; children: React.ReactNode }) {
  return (
    <Tooltip>
      <TooltipTrigger render={<Button variant="outline" size="icon-sm" aria-label={etichetta} onClick={e => { e.stopPropagation(); onClick() }} />}>{children}</TooltipTrigger>
      <TooltipContent>{etichetta}</TooltipContent>
    </Tooltip>
  )
}

function Filtro({ onRimuovi, children }: { onRimuovi: () => void; children: React.ReactNode }) {
  return (
    <Badge variant="secondary" className="gap-1 pr-1">
      {children}
      <button type="button" aria-label="Rimuovi filtro" className="rounded-sm p-0.5 hover:bg-foreground/10" onClick={onRimuovi}><X className="size-3" /></button>
    </Badge>
  )
}

function SchedaUtenteSheet({ selezionato, onChiudi, onTab }: {
  selezionato: { utente: UtenteRicerche; tab: string } | null; onChiudi: () => void; onTab: (tab: string) => void
}) {
  const can = usePermessi()
  const id = selezionato?.utente.idAnagrafica
  const scheda = useQuery({ queryKey: ['utente-ricerche', id], queryFn: () => api<SchedaUtente>(`/api/ricerche-salvate/utenti/${id}`), enabled: id != null })
  const [aperta, setAperta] = useState<number | null>(null)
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
  return (
    <>
      <Sheet open={!!selezionato} onOpenChange={o => !o && onChiudi()}>
        <SheetContent side="right" className="w-full data-[side=right]:sm:max-w-160">
          <SheetHeader><SheetTitle>{u ? `${u.nome ?? ''} ${u.cognome}`.trim() : ''}</SheetTitle></SheetHeader>
          <div className="flex-1 overflow-auto px-4 pb-4">
            {scheda.isFetching && !s && <LoaderCircle className="mx-auto mt-8 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />}
            {scheda.isError && <Alert variant="destructive"><AlertDescription>{scheda.error.message}</AlertDescription></Alert>}
            {s && selezionato && (
              <Tabs value={selezionato.tab} onValueChange={v => onTab(String(v))}>
                <TabsList>
                  <TabsTrigger value="anagrafica">Anagrafica</TabsTrigger>
                  <TabsTrigger value="ricerche">Ricerche salvate ({s.ricerche.length})</TabsTrigger>
                </TabsList>
                <TabsContent value="anagrafica" className="pt-3">
                  <dl className="grid grid-cols-[10rem_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">
                    <Campo label="Nome">{val(s.nome)}</Campo>
                    <Campo label="Cognome">{val(s.cognome)}</Campo>
                    <Campo label="Email">{s.email ? <a className="underline" href={`mailto:${encodeURIComponent(s.email)}`}>{s.email}</a> : '—'}</Campo>
                    <Campo label="Telefono">{s.telefono ? <a className="underline" href={`tel:${s.telefono}`}>{s.telefono}</a> : '—'}</Campo>
                    <Campo label="Codice fiscale">{val(s.codiceFiscale)}</Campo>
                    <Campo label="Username">{val(s.username)}</Campo>
                    <Campo label="Attivo">{s.attivo ? 'Sì' : 'No'}</Campo>
                    <Campo label="Data creazione">{data(s.dataCreazione)}</Campo>
                  </dl>
                </TabsContent>
                <TabsContent value="ricerche" className="space-y-2 pt-3">
                  {s.ricerche.length === 0 && <p className="py-6 text-center text-muted-foreground">Nessuna ricerca salvata.</p>}
                  {s.ricerche.map(r => (
                    // una sola ricerca aperta alla volta (come el-collapse accordion)
                    <Collapsible key={r.id} open={aperta === r.id} onOpenChange={o => setAperta(o ? r.id : null)} className="rounded-lg border">
                      <CollapsibleTrigger className="flex w-full items-center justify-between gap-2 px-3 py-2 text-left text-sm font-medium">
                        {r.descrizione || `Ricerca #${r.id}`}
                        <ChevronDown className={cn('size-4 shrink-0 transition-transform', aperta === r.id && 'rotate-180')} />
                      </CollapsibleTrigger>
                      <CollapsibleContent className="space-y-3 border-t px-3 py-3">
                        <dl className="grid grid-cols-[10rem_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">
                          <Campo label="Data inserimento">{data(r.dataInserimento)}</Campo>
                          <Campo label="Ultima visualizzazione">{data(r.ultimaVisualizzazione)}</Campo>
                          <Campo label="Notifiche e-mail">{r.notificheMail ? 'Attive' : 'Non attive'}</Campo>
                          {r.parametri?.map((p, i) => <Campo key={i} label={p.etichetta}>{p.valore}</Campo>)}
                        </dl>
                        {r.parametri === null && <Alert><AlertDescription>Parametri non leggibili</AlertDescription></Alert>}
                        {motivoNoSimula(r)
                          ? (
                            <Tooltip>
                              {/* span: un pulsante disabilitato non riceve il passaggio del mouse */}
                              <TooltipTrigger render={<span className="inline-block" tabIndex={0} />}>
                                <Button size="sm" disabled><Play />Simula ricerca</Button>
                              </TooltipTrigger>
                              <TooltipContent>{motivoNoSimula(r)}</TooltipContent>
                            </Tooltip>
                          )
                          : <Button size="sm" onClick={() => simula(r)}><Play />Simula ricerca</Button>}
                      </CollapsibleContent>
                    </Collapsible>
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
                        <TableHead className="text-right">Prezzo base</TableHead><TableHead>Data vendita</TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {sim.data.rows.length === 0 && <TableRow><TableCell colSpan={5} className="text-center text-muted-foreground">Nessun annuncio.</TableCell></TableRow>}
                      {sim.data.rows.map((a, i) => (
                        <TableRow key={a.id ?? i}>
                          <TableCell className="whitespace-normal">{lottoDi(a)}</TableCell><TableCell>{val(a.tipologiaBene)}</TableCell><TableCell>{val(a.comune)}</TableCell>
                          <TableCell className="text-right">{euro(a.prezzoBase)}</TableCell><TableCell>{data(a.dataVendita)}</TableCell>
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
