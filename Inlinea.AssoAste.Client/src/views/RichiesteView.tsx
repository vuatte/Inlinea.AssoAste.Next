import { useEffect, useState } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { getRouteApi, Link } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { RefreshCw } from 'lucide-react'
import { api, etichetta, type Assegnatario, type Elenco, type RichiestaRiga, type Stato } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { DataTable } from '@/components/DataTable'
import { IntestazioneOrdinabile } from '@/components/IntestazioneOrdinabile'
import { Paginazione } from '@/components/Paginazione'
import { data, dataRelativa } from '@/lib/formato'
import { usePermessi } from '@/lib/auth'
import { classiEsito, classiStato } from '@/lib/stati'
import { cn } from '@/lib/utils'

export type RicercaRichieste = { page?: number; pageSize?: number; q?: string; statoId?: number; sort?: string; assegnatoA?: string }

const route = getRouteApi('/')
const DIMENSIONI = [25, 50, 100]
const PREDEFINITO = '-creatoIl'

/** Intestazione ordinabile: legge e scrive il sort nell'URL della rotta. */
function Ordina({ campo, etichetta }: { campo: string; etichetta: string }) {
  const { sort } = route.useSearch()
  const navigate = route.useNavigate()
  return <IntestazioneOrdinabile campo={campo} etichetta={etichetta} sort={sort} predefinito={PREDEFINITO} onSort={s => navigate({ search: p => ({ ...p, sort: s, page: undefined }), replace: true })} />
}

const Badge = ({ classi, children }: { classi: string; children: React.ReactNode }) =>
  <span className={cn('inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap', classi)}>{children}</span>

const features = tableFeatures({})
const col = createColumnHelper<typeof features, RichiestaRiga>()
const colonne = col.columns([
  col.accessor('ticket', {
    header: () => <Ordina campo="numero" etichetta="Richiesta" />,
    cell: c => (
      <div className="min-w-48">
        {/* il link rende la riga raggiungibile da tastiera; il click sulla riga intera resta una scorciatoia */}
        <Link to="/richieste/$id" params={{ id: c.row.original.id }} className="font-mono text-xs font-semibold whitespace-nowrap hover:underline" onClick={e => e.stopPropagation()}>{c.getValue()}</Link>
        <div className="text-muted-foreground">{c.row.original.titolo ?? 'Senza titolo'}</div>
      </div>
    ),
  }),
  col.accessor('contatto', {
    header: () => <Ordina campo="cliente" etichetta="Cliente" />,
    cell: c => (
      <div>
        <LinkCliente id={c.row.original.contattoId} nome={c.getValue()} />
        {c.row.original.email && <div className="text-muted-foreground">{c.row.original.email}</div>}
      </div>
    ),
  }),
  col.accessor('stato', {
    header: () => <Ordina campo="stato" etichetta="Stato" />,
    cell: c => <Badge classi={classiStato(c.row.original.statoId)}>{c.getValue()}</Badge>,
  }),
  col.display({
    id: 'esiti',
    header: 'Contratto · Pagamento',
    cell: c => (
      <div className="flex flex-wrap items-center gap-1">
        {c.row.original.contratto ? <Badge classi={classiEsito(c.row.original.contratto)}>{etichetta(c.row.original.contratto)}</Badge> : <span className="text-muted-foreground">—</span>}
        <span className="text-muted-foreground">·</span>
        {c.row.original.pagamento ? <Badge classi={classiEsito(c.row.original.pagamento)}>{etichetta(c.row.original.pagamento)}</Badge> : <span className="text-muted-foreground">—</span>}
      </div>
    ),
  }),
  col.accessor('assegnatari', {
    header: () => <Ordina campo="assegnato" etichetta="Assegnata a" />,
    cell: c => c.getValue().length ? c.getValue().map(a => a.nome).join(', ') : <span className="text-muted-foreground">—</span>,
  }),
  col.accessor('creatoIl', {
    header: () => <Ordina campo="creatoIl" etichetta="Creata" />,
    cell: c => <div className="whitespace-nowrap">{data(c.getValue())}<div className="text-muted-foreground">{dataRelativa(c.getValue())}</div></div>,
  }),
])
const NESSUNA: RichiestaRiga[] = []

export function RichiesteView() {
  const ricerca = route.useSearch()
  const navigate = route.useNavigate()
  const pagina = ricerca.page ?? 1
  const perPagina = DIMENSIONI.includes(ricerca.pageSize ?? 0) ? ricerca.pageSize! : 25

  const aggiorna = (cambi: RicercaRichieste) => navigate({ search: prev => ({ ...prev, ...cambi }), replace: true })

  // la casella aggiorna l'URL dopo 300 ms: evita una chiamata per ogni tasto
  const [testo, setTesto] = useState(ricerca.q ?? '')
  // avanti/indietro del browser: la casella si riallinea all'URL (solo se diverso, così non tocca il testo che si sta scrivendo)
  const [qVisto, setQVisto] = useState(ricerca.q)
  if (qVisto !== ricerca.q) {
    setQVisto(ricerca.q)
    if ((testo.trim() || undefined) !== ricerca.q) setTesto(ricerca.q ?? '')
  }
  useEffect(() => {
    const t = setTimeout(() => {
      const q = testo.trim() || undefined
      if (q !== ricerca.q) void aggiorna({ q, page: undefined })
    }, 300)
    return () => clearTimeout(t)
  }, [testo]) // eslint-disable-line react-hooks/exhaustive-deps -- solo al cambio del testo

  const stati = useQuery({ queryKey: ['stati'], queryFn: () => api<Stato[]>('/incidenti/stati'), staleTime: Infinity })
  const assegnatari = useQuery({ queryKey: ['richieste', 'assegnatari'], queryFn: () => api<Assegnatario[]>('/incidenti/assegnatari') })
  const elenco = useQuery({
    queryKey: ['richieste', { pagina, perPagina, q: ricerca.q, statoId: ricerca.statoId, sort: ricerca.sort, assegnatoA: ricerca.assegnatoA }],
    queryFn: () => {
      const p = new URLSearchParams({ page: String(pagina), pageSize: String(perPagina) })
      if (ricerca.statoId != null) p.set('statoId', String(ricerca.statoId))
      if (ricerca.q) p.set('q', ricerca.q)
      if (ricerca.sort) p.set('sort', ricerca.sort)
      if (ricerca.assegnatoA) p.set('assegnatoA', ricerca.assegnatoA)
      return api<Elenco>(`/incidenti?${p}`)
    },
    placeholderData: keepPreviousData, // la tabella resta visibile mentre arriva la pagina successiva
    refetchInterval: 30_000, // stati cambiati da webhook (firma, pagamento); fermo con la scheda del browser nascosta
  })

  const table = useTable({ features, columns: colonne, data: elenco.data?.items ?? NESSUNA })
  const conteggi = elenco.data?.conteggi
  const nPerStato = (id: number) => conteggi?.perStato.find(s => s.statoId === id)?.n ?? 0

  // Schede: una sola evidenziata. "Tutte" toglie lo stato e il filtro "me" (resta un'eventuale persona scelta nella tendina);
  // "Le mie" = assegnate a me senza stato; uno stato tiene l'assegnatario.
  const soloMie = ricerca.assegnatoA === 'me'
  const mieAttiva = soloMie && ricerca.statoId == null
  const schede = [
    {
      // con "me" attivo i conteggi sono filtrati su di me: il totale di "Tutte" non si conosce, quindi non si mostra
      chiave: 'tutte', nome: 'Tutte', n: soloMie ? undefined : conteggi?.tutte, attiva: ricerca.statoId == null && !mieAttiva,
      vai: () => aggiorna({ statoId: undefined, assegnatoA: soloMie ? undefined : ricerca.assegnatoA, page: undefined }),
    },
    { chiave: 'mie', nome: 'Le mie', n: conteggi?.mie, attiva: mieAttiva, vai: () => aggiorna({ assegnatoA: 'me', statoId: undefined, page: undefined }) },
    ...(stati.data ?? []).map(s => ({
      chiave: String(s.id), nome: s.nome, n: conteggi ? nPerStato(s.id) : undefined, attiva: ricerca.statoId === s.id,
      vai: () => aggiorna({ statoId: s.id, page: undefined }),
    })),
  ]
  const opzioniAssegnato = [
    { value: null as string | null, label: 'Tutti' },
    { value: 'me', label: 'Le mie' },
    ...(assegnatari.data ?? []).map(a => ({ value: a.account as string | null, label: a.nome })),
  ]

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">Richieste</h1>

      <div role="tablist" aria-label="Filtra per stato" className="flex flex-wrap gap-1.5">
        {schede.map(s => (
          <button
            key={s.chiave} type="button" role="tab" aria-selected={s.attiva} onClick={s.vai}
            className={cn(
              'inline-flex items-center gap-1.5 rounded-lg border px-3 py-1.5 text-sm transition-colors',
              s.attiva ? 'border-primary bg-primary text-primary-foreground' : 'hover:bg-muted',
            )}
          >
            {s.nome}
            {s.n !== undefined && <span className={cn('font-semibold tabular-nums', !s.attiva && 'text-foreground')}>{s.n}</span>}
          </button>
        ))}
      </div>

      <div className="flex flex-wrap gap-3">
        <Input value={testo} onChange={e => setTesto(e.target.value)} placeholder="Cerca per numero, titolo, cliente, e-mail" className="w-88" aria-label="Cerca" />
        <Select items={opzioniAssegnato} value={ricerca.assegnatoA ?? null} onValueChange={v => aggiorna({ assegnatoA: v ?? undefined, page: undefined })}>
          <SelectTrigger className="w-56" aria-label="Assegnata a"><span className="text-muted-foreground">Assegnata a:</span><SelectValue /></SelectTrigger>
          <SelectContent>
            {opzioniAssegnato.map(o => <SelectItem key={o.value ?? 'tutti'} value={o.value}>{o.label}</SelectItem>)}
          </SelectContent>
        </Select>
        <Button variant="outline" size="icon" title="Aggiorna" aria-label="Aggiorna" disabled={elenco.isFetching} onClick={() => void elenco.refetch()}>
          <RefreshCw className={cn(elenco.isFetching && 'animate-spin')} />
        </Button>
      </div>

      {elenco.isError && <Alert variant="destructive"><AlertDescription>{elenco.error.message}</AlertDescription></Alert>}

      <DataTable
        table={table} caricamento={elenco.isPending} righeScheletro={8} vuoto="Nessuna richiesta trovata." className="rounded-lg border"
        inAggiornamento={elenco.isFetching && elenco.isPlaceholderData}
        onRiga={r => navigate({ to: '/richieste/$id', params: { id: r.id } })}
      />
      <Paginazione
        totale={elenco.data?.total ?? 0} pagina={pagina} perPagina={perPagina} dimensioni={DIMENSIONI} riepilogo={`${elenco.data?.total ?? 0} richieste`}
        onPagina={page => aggiorna({ page })} onPerPagina={pageSize => aggiorna({ pageSize, page: undefined })}
      />
    </div>
  )
}

/** Nome del cliente: link alla scheda solo con il permesso clienti.visualizza. */
function LinkCliente({ id, nome }: { id: string; nome: string }) {
  const can = usePermessi()
  if (!can('clienti.visualizza')) return nome
  return <Link to="/clienti/$id" params={{ id }} className="text-primary hover:underline" onClick={e => e.stopPropagation()}>{nome}</Link>
}
