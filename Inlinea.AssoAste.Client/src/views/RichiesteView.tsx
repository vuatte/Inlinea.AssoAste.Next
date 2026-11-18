import { useEffect, useState } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { getRouteApi, Link } from '@tanstack/react-router'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { api, etichetta, type Elenco, type RichiestaRiga, type Stato } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { DataTable } from '@/components/DataTable'
import { Paginazione } from '@/components/Paginazione'
import { data } from '@/lib/formato'
import { usePermessi } from '@/lib/auth'

export type RicercaRichieste = { page?: number; pageSize?: number; q?: string; statoId?: number }

const route = getRouteApi('/')
const DIMENSIONI = [25, 50, 100]

const features = tableFeatures({})
const col = createColumnHelper<typeof features, RichiestaRiga>()
const colonne = col.columns([
  col.accessor('ticket', {
    header: 'Numero',
    // il link rende la riga raggiungibile da tastiera; il click sulla riga intera resta una scorciatoia
    cell: c => <Link to="/richieste/$id" params={{ id: c.row.original.id }} className="font-medium whitespace-nowrap hover:underline" onClick={e => e.stopPropagation()}>{c.getValue()}</Link>,
  }),
  col.accessor('contatto', { header: 'Cliente', cell: c => <LinkCliente id={c.row.original.contattoId} nome={c.getValue()} /> }),
  col.accessor('titolo', { header: 'Titolo' }),
  col.accessor('stato', { header: 'Stato' }),
  col.accessor('contratto', { header: 'Contratto', cell: c => etichetta(c.getValue()) }),
  col.accessor('pagamento', { header: 'Pagamento', cell: c => etichetta(c.getValue()) }),
  col.accessor('creatoIl', { header: 'Creata il', cell: c => data(c.getValue()) }),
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
  useEffect(() => {
    const t = setTimeout(() => {
      const q = testo.trim() || undefined
      if (q !== ricerca.q) void aggiorna({ q, page: undefined })
    }, 300)
    return () => clearTimeout(t)
  }, [testo]) // eslint-disable-line react-hooks/exhaustive-deps -- solo al cambio del testo

  const stati = useQuery({ queryKey: ['stati'], queryFn: () => api<Stato[]>('/incidenti/stati'), staleTime: Infinity })
  const elenco = useQuery({
    queryKey: ['richieste', { pagina, perPagina, q: ricerca.q, statoId: ricerca.statoId }],
    queryFn: () => {
      const p = new URLSearchParams({ page: String(pagina), pageSize: String(perPagina) })
      if (ricerca.statoId != null) p.set('statoId', String(ricerca.statoId))
      if (ricerca.q) p.set('q', ricerca.q)
      return api<Elenco>(`/incidenti?${p}`)
    },
    placeholderData: keepPreviousData, // la tabella resta visibile mentre arriva la pagina successiva
  })

  const table = useTable({ features, columns: colonne, data: elenco.data?.items ?? NESSUNA })
  const opzioniStato = [{ value: null, label: 'Tutti gli stati' }, ...(stati.data ?? []).map(s => ({ value: s.id as number | null, label: s.nome }))]

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold">Richieste</h1>
      <div className="flex flex-wrap gap-3">
        <Input value={testo} onChange={e => setTesto(e.target.value)} placeholder="Cerca per numero, titolo, cliente, e-mail" className="w-88" aria-label="Cerca" />
        <Select items={opzioniStato} value={ricerca.statoId ?? null} onValueChange={v => aggiorna({ statoId: v ?? undefined, page: undefined })}>
          <SelectTrigger className="w-56" aria-label="Stato"><SelectValue /></SelectTrigger>
          <SelectContent>
            {opzioniStato.map(o => <SelectItem key={o.value ?? 'tutti'} value={o.value}>{o.label}</SelectItem>)}
          </SelectContent>
        </Select>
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
