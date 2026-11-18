import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useRouter } from '@tanstack/react-router'
import { useForm } from '@tanstack/react-form'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { Info, Plus } from 'lucide-react'
import { api, type PermessoCatalogo, type RuoloAccesso, type RuoloInput } from '@/api'
import { conferma } from '@/components/conferma'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Textarea } from '@/components/ui/textarea'
import { meQuery } from '@/lib/auth'

const msg = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

type Azioni = { salvando: boolean; apri: (r: RuoloAccesso) => void; elimina: (r: RuoloAccesso) => void }
const az = (c: { table: { options: { meta?: unknown } } }) => c.table.options.meta as Azioni

const features = tableFeatures({})
const col = createColumnHelper<typeof features, RuoloAccesso>()
const NESSUNO: RuoloAccesso[] = []
const colonne = col.columns([
  col.accessor('nome', {
    header: 'Nome',
    cell: c => <span className="flex items-center gap-2">{c.getValue()}{c.row.original.sistema && <Badge variant="secondary">Sistema</Badge>}</span>,
  }),
  col.accessor('descrizione', { header: 'Descrizione', cell: c => c.getValue() || '—' }),
  col.accessor('permessi', { header: 'Permessi', cell: c => c.getValue().length }),
  col.display({
    id: 'azioni',
    cell: c => {
      const r = c.row.original
      const a = az(c)
      return (
        <span className="flex justify-end gap-2">
          {r.sistema
            ? <Button size="sm" variant="outline" onClick={() => a.apri(r)}>Visualizza</Button>
            : <>
              <Button size="sm" variant="outline" disabled={a.salvando} onClick={() => a.apri(r)}>Modifica</Button>
              <Button size="sm" variant="destructive" disabled={a.salvando} onClick={() => a.elimina(r)}>Elimina</Button>
            </>}
        </span>
      )
    },
  }),
])

export function RuoliView() {
  const queryClient = useQueryClient()
  const ruoli = useQuery({ queryKey: ['accessi', 'ruoli'], queryFn: () => api<RuoloAccesso[]>('/api/accessi/ruoli') })
  const catalogo = useQuery({ queryKey: ['accessi', 'permessi'], queryFn: () => api<PermessoCatalogo[]>('/api/accessi/permessi'), staleTime: Infinity })
  const [salvando, setSalvando] = useState(false)
  const [erroreElimina, setErroreElimina] = useState('')
  // undefined = dialog chiuso, null = nuovo ruolo
  const [sel, setSel] = useState<RuoloAccesso | null | undefined>(undefined)

  async function elimina(r: RuoloAccesso) {
    if (salvando) return
    setErroreElimina('')
    if (!(await conferma({ titolo: 'Conferma', testo: `Eliminare il ruolo "${r.nome}"?`, conferma: 'Elimina', pericolosa: true }))) return
    setSalvando(true)
    try {
      await api(`/api/accessi/ruoli/${r.id}`, { method: 'DELETE' })
      await queryClient.invalidateQueries({ queryKey: ['accessi'] })
    } catch (e) { setErroreElimina(msg(e, 'Errore di eliminazione.')) } finally { setSalvando(false) }
  }

  const table = useTable({ features, columns: colonne, data: ruoli.data ?? NESSUNO, meta: { salvando, apri: setSel, elimina } satisfies Azioni })
  const caricamento = ruoli.isPending || catalogo.isPending
  const errore = ruoli.error ?? catalogo.error

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Ruoli e permessi</h1>
        <Button disabled={caricamento || !catalogo.data?.length} onClick={() => setSel(null)}><Plus />Nuovo ruolo</Button>
      </div>

      <Alert><Info /><AlertDescription>Le modifiche a ruoli e permessi valgono entro circa un minuto (cache dei permessi).</AlertDescription></Alert>
      {errore && <Alert variant="destructive"><AlertDescription>{errore.message}</AlertDescription></Alert>}
      {erroreElimina && (
        <Alert variant="destructive">
          <AlertDescription className="flex items-center justify-between gap-2">
            {erroreElimina}
            <Button size="sm" variant="ghost" onClick={() => setErroreElimina('')}>Chiudi</Button>
          </AlertDescription>
        </Alert>
      )}

      <Card className="p-0">
        <Table>
          <TableHeader>
            {table.getHeaderGroups().map(g => (
              <TableRow key={g.id}>{g.headers.map(h => <TableHead key={h.id}><table.FlexRender header={h} /></TableHead>)}</TableRow>
            ))}
          </TableHeader>
          <TableBody>
            {caricamento
              ? Array.from({ length: 4 }, (_, i) => <TableRow key={i}><TableCell colSpan={colonne.length}><Skeleton className="h-5 w-full" /></TableCell></TableRow>)
              : table.getRowModel().rows.length === 0
                ? <TableRow><TableCell colSpan={colonne.length} className="h-24 text-center text-muted-foreground">Nessun ruolo.</TableCell></TableRow>
                : table.getRowModel().rows.map(r => (
                  <TableRow key={r.id}>{r.getAllCells().map(c => <TableCell key={c.id} className="whitespace-normal"><table.FlexRender cell={c} /></TableCell>)}</TableRow>
                ))}
          </TableBody>
        </Table>
      </Card>

      {sel !== undefined && <DialogRuolo key={sel?.id ?? 'nuovo'} ruolo={sel} catalogo={catalogo.data ?? []} onChiudi={() => setSel(undefined)} />}
    </div>
  )
}

function DialogRuolo({ ruolo, catalogo, onChiudi }: { ruolo: RuoloAccesso | null; catalogo: PermessoCatalogo[]; onChiudi: () => void }) {
  const queryClient = useQueryClient()
  const router = useRouter()
  const me = useQuery(meQuery).data
  const soloLettura = !!ruolo?.sistema // ruoli di sistema: il Backend rifiuta ogni modifica (409)
  const [errore, setErrore] = useState('')

  // permessi raggruppati per area, nell'ordine del catalogo
  const m = new Map<string, PermessoCatalogo[]>()
  for (const p of catalogo) m.set(p.gruppo, [...(m.get(p.gruppo) ?? []), p])
  const gruppi = [...m].map(([nome, permessi]) => ({ nome, permessi }))

  const form = useForm({
    defaultValues: { nome: ruolo?.nome ?? '', descrizione: ruolo?.descrizione ?? '', permessi: ruolo ? [...ruolo.permessi] : [] as string[] },
    onSubmit: async ({ value }) => {
      if (soloLettura) return
      setErrore('')
      try {
        const body: RuoloInput = { nome: value.nome.trim(), descrizione: value.descrizione.trim() || null, permessi: value.permessi }
        await api(ruolo ? `/api/accessi/ruoli/${ruolo.id}` : '/api/accessi/ruoli', { method: ruolo ? 'PUT' : 'POST', body: JSON.stringify(body) })
        onChiudi()
        await queryClient.invalidateQueries({ queryKey: ['accessi'] })
        // aggiornamento del profilo solo se il ruolo modificato è tra i ruoli dell'utente corrente (me.ruoli contiene i nomi originali)
        if (ruolo && me?.ruoli.includes(ruolo.nome)) {
          await queryClient.invalidateQueries({ queryKey: meQuery.queryKey })
          await router.invalidate()
        }
      } catch (e) { setErrore(msg(e, 'Errore di salvataggio.')) }
    },
  })

  return (
    <Dialog open onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-xl">
        <form onSubmit={e => { e.preventDefault(); void form.handleSubmit() }} className="space-y-4">
          <DialogHeader><DialogTitle>{soloLettura ? `Ruolo ${ruolo?.nome}` : ruolo ? 'Modifica ruolo' : 'Nuovo ruolo'}</DialogTitle></DialogHeader>
          {soloLettura && <Alert><Info /><AlertDescription>Ruolo di sistema: non è modificabile né eliminabile.</AlertDescription></Alert>}
          {errore && <Alert variant="destructive"><AlertDescription>{errore}</AlertDescription></Alert>}
          <fieldset disabled={soloLettura} className="space-y-4">
            <form.Field name="nome" validators={{ onSubmit: ({ value }) => (value.trim() ? undefined : 'Nome obbligatorio.') }}>
              {f => (
                <div className="space-y-2">
                  <Label htmlFor="nome-ruolo">Nome *</Label>
                  <Input id="nome-ruolo" maxLength={100} required value={f.state.value} onChange={e => f.handleChange(e.target.value)} onBlur={f.handleBlur} aria-invalid={!!f.state.meta.errors.length} />
                  {f.state.meta.errors.length > 0 && <p className="text-sm text-destructive">{f.state.meta.errors.join(' ')}</p>}
                </div>
              )}
            </form.Field>
            <form.Field name="descrizione">
              {f => (
                <div className="space-y-2">
                  <Label htmlFor="descrizione-ruolo">Descrizione</Label>
                  <Textarea id="descrizione-ruolo" rows={2} value={f.state.value} onChange={e => f.handleChange(e.target.value)} />
                </div>
              )}
            </form.Field>
            <form.Field name="permessi">
              {f => {
                const sel = f.state.value
                const imposta = (codici: string[], on: boolean) =>
                  f.handleChange(on ? [...new Set([...sel, ...codici])] : sel.filter(c => !codici.includes(c)))
                return (
                  <div className="space-y-3">
                    <p className="text-sm font-medium">Permessi</p>
                    {gruppi.map(g => {
                      const codici = g.permessi.map(p => p.codice)
                      return (
                        <div key={g.nome} className="space-y-2">
                          <Label className="font-normal">
                            <Checkbox disabled={soloLettura} checked={codici.every(c => sel.includes(c))} onCheckedChange={on => imposta(codici, on)} />
                            <span><strong>{g.nome}</strong> (seleziona tutti)</span>
                          </Label>
                          <div className="flex flex-col gap-2 pl-6">
                            {g.permessi.map(p => (
                              <Label key={p.codice} className="font-normal">
                                <Checkbox disabled={soloLettura} checked={sel.includes(p.codice)} onCheckedChange={on => imposta([p.codice], on)} />
                                {p.etichetta}
                              </Label>
                            ))}
                          </div>
                        </div>
                      )
                    })}
                    {/* permessi del ruolo non presenti nel catalogo (non dovrebbe accadere): visibili, non si perdono in silenzio */}
                    {sel.filter(c => !catalogo.some(p => p.codice === c)).map(c => <div key={c} className="text-sm">{c}</div>)}
                  </div>
                )
              }}
            </form.Field>
          </fieldset>
          <form.Subscribe selector={s => s.isSubmitting}>
            {invio => (
              <DialogFooter>
                <Button type="button" variant="outline" disabled={invio} onClick={onChiudi}>{soloLettura ? 'Chiudi' : 'Annulla'}</Button>
                {!soloLettura && <Button type="submit" disabled={invio}>Salva</Button>}
              </DialogFooter>
            )}
          </form.Subscribe>
        </form>
      </DialogContent>
    </Dialog>
  )
}
