import { useMemo, useState, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { useForm } from '@tanstack/react-form'
import { Plus, Trash2 } from 'lucide-react'
import { api, type Prodotto, type ProdottoInput } from '@/api'
import { destinatariStaffQuery } from '@/lib/destinatariStaff'
import { validaProdotto, valoreComponenti } from '@/lib/prodotti'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Combobox, ComboboxContent, ComboboxEmpty, ComboboxInput, ComboboxItem, ComboboxList } from '@/components/ui/combobox'
import { CampoNumero } from '@/components/CampoNumero'
import { Switch } from '@/components/ui/switch'
import { DataTable } from '@/components/DataTable'
import { IntestazioneOrdinabile } from '@/components/IntestazioneOrdinabile'
import { euro } from '@/lib/formato'

// Valori dell'option set CRM var_tipopacchetto; null = nessuna famiglia (es. bollo).
const tipi = [{ valore: 806350000, nome: 'Acquirenti' }, { valore: 806350001, nome: 'Venditori' }]
const nomeTipo = (v: number | null) => tipi.find(t => t.valore === v)?.nome ?? '—'
const opzioniTipo = [{ value: null as number | null, label: 'Nessuno' }, ...tipi.map(t => ({ value: t.valore as number | null, label: t.nome }))]
const vuoto = (): ProdottoInput => ({ nome: '', tipoPacchetto: null, prezzo: 0, aliquotaIva: 22, attivo: true, componenti: [], richiedeBollo: false, bolloDigitale: false, destinatariStaffIds: [] })

type Riga = Prodotto & { descrizione: string; valore: number; notifica: string }
const features = tableFeatures({})
const col = createColumnHelper<typeof features, Riga>()
// Valore di confronto per colonna ordinabile (il Tipo si ordina per nome, non per codice).
const chiavi: Record<string, (r: Riga) => string | number> = {
  nome: r => r.nome, tipo: r => nomeTipo(r.tipoPacchetto), prezzo: r => r.prezzo, iva: r => r.aliquotaIva, stato: r => Number(r.attivo),
}
const creaColonne = (ordina: (campo: string, etichetta: string) => ReactNode) => col.columns([
  col.accessor('nome', {
    header: () => ordina('nome', 'Nome'),
    cell: c => (
      <>
        {c.getValue()} {c.row.original.componenti.length > 0 && <Badge variant="outline" className="border-amber-500/50 text-amber-700 dark:text-amber-300">Bundle</Badge>}
        {c.row.original.componenti.length > 0 && <div className="text-xs text-muted-foreground">{c.row.original.descrizione}</div>}
      </>
    ),
  }),
  col.accessor('tipoPacchetto', { header: () => ordina('tipo', 'Tipo'), cell: c => nomeTipo(c.getValue()) }),
  col.accessor('prezzo', {
    header: () => <div className="text-right">{ordina('prezzo', 'Prezzo')}</div>,
    cell: c => (
      <div className="text-right">
        {euro(c.getValue())}
        {c.row.original.componenti.length > 0 && c.row.original.valore > c.getValue() && (
          <div className="text-xs text-muted-foreground">invece di <s>{euro(c.row.original.valore)}</s></div>
        )}
      </div>
    ),
  }),
  col.accessor('aliquotaIva', { header: () => <div className="text-right">{ordina('iva', 'IVA')}</div>, cell: c => <div className="text-right">{c.getValue()}%</div> }),
  col.accessor('notifica', { header: 'Notifica a', cell: c => c.getValue() || '—' }),
  col.accessor('attivo', {
    header: () => ordina('stato', 'Stato'),
    cell: c => <Badge variant={c.getValue() ? 'default' : 'secondary'}>{c.getValue() ? 'Attivo' : 'Disattivo'}</Badge>,
  }),
])

type Selezione = { prodotto: Prodotto | null } // prodotto null = nuovo

export function ProdottiView() {
  const elenco = useQuery({ queryKey: ['prodotti'], queryFn: () => api<Prodotto[]>('/api/prodotti') })
  const destinatari = useQuery(destinatariStaffQuery)
  const [cerca, setCerca] = useState('')
  const [soloAttivi, setSoloAttivi] = useState(true)
  const [sel, setSel] = useState<Selezione | null>(null)
  // "campo" o "-campo"; undefined = ordine del Backend (attivi prima, poi per nome)
  const [sort, setSort] = useState<string>()

  const prodotti = elenco.data
  const perId = useMemo(() => new Map((prodotti ?? []).map(p => [p.id, p])), [prodotti])
  const nomiDestinatari = useMemo(() => new Map((destinatari.data ?? []).map(d => [d.id, d.nome])), [destinatari.data])
  const righe = useMemo<Riga[]>(() => {
    const q = cerca.trim().toLowerCase()
    const r = (prodotti ?? [])
      .filter(p => (!soloAttivi || p.attivo) && (!q || p.nome.toLowerCase().includes(q)))
      .map(p => ({ ...p, descrizione: descriviComponenti(p, perId), valore: valoreComponenti(p.componenti, perId), notifica: p.destinatariStaff.map(i => nomiDestinatari.get(i)).filter(Boolean).join(', ') }))
    if (!sort) return r
    const chiave = chiavi[sort.replace(/^-/, '')]
    const verso = sort.startsWith('-') ? -1 : 1
    return r.sort((a, b) => {
      const x = chiave(a), y = chiave(b)
      return verso * (typeof x === 'string' ? x.localeCompare(String(y), 'it', { sensitivity: 'base' }) : x - (y as number))
    })
  }, [prodotti, perId, nomiDestinatari, cerca, soloAttivi, sort])

  const colonne = useMemo(
    () => creaColonne((campo, etichetta) => <IntestazioneOrdinabile campo={campo} etichetta={etichetta} sort={sort} predefinito="" onSort={setSort} />),
    [sort],
  )
  const table = useTable({ features, columns: colonne, data: righe })

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Prodotti</h1>
        <Button disabled={elenco.isPending} onClick={() => setSel({ prodotto: null })}><Plus />Nuovo prodotto</Button>
      </div>
      <p className="text-muted-foreground">Catalogo dei prodotti acquistabili. I prodotti non si eliminano perché restano nelle richieste già fatte: si disattivano.</p>

      {elenco.isError && <Alert variant="destructive"><AlertDescription>{elenco.error.message}</AlertDescription></Alert>}

      <Card>
        <CardContent className="space-y-4">
          <div className="flex flex-wrap items-center gap-4">
            <Input value={cerca} onChange={e => setCerca(e.target.value)} placeholder="Cerca per nome" className="w-72" aria-label="Cerca per nome" />
            <Label className="font-normal"><Checkbox checked={soloAttivi} onCheckedChange={setSoloAttivi} />Solo attivi</Label>
          </div>
          <DataTable
            table={table} caricamento={elenco.isPending} vuoto="Nessun prodotto."
            onRiga={prodotto => setSel({ prodotto })}
            azioni={prodotto => <Button size="sm" variant="outline" onClick={() => setSel({ prodotto })}>Modifica</Button>}
          />
        </CardContent>
      </Card>

      <Dialog open={!!sel} onOpenChange={o => !o && setSel(null)}>
        <DialogContent className="sm:max-w-2xl">
          {/* key: ogni apertura riparte dai valori del prodotto scelto */}
          {sel && <ModuloProdotto key={sel.prodotto?.id ?? 'nuovo'} prodotto={sel.prodotto} prodotti={prodotti ?? []} perId={perId} onChiudi={() => setSel(null)} />}
        </DialogContent>
      </Dialog>
    </div>
  )
}

function descriviComponenti(p: Prodotto, perId: Map<string, Prodotto>) {
  return p.componenti.map(c => `${c.quantita > 1 ? `${c.quantita} × ` : ''}${perId.get(c.prodottoId)?.nome ?? '?'}`).join(' + ')
}

function ModuloProdotto({ prodotto, prodotti, perId, onChiudi }: { prodotto: Prodotto | null; prodotti: Prodotto[]; perId: Map<string, Prodotto>; onChiudi: () => void }) {
  const queryClient = useQueryClient()
  const destinatari = useQuery(destinatariStaffQuery)
  const id = prodotto?.id ?? null
  const salva = useMutation({
    mutationFn: (v: ProdottoInput) =>
      api(id ? `/api/prodotti/${id}` : '/api/prodotti', { method: id ? 'PUT' : 'POST', body: JSON.stringify({ ...v, nome: v.nome.trim() }) }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['prodotti'] })
      onChiudi()
    },
  })

  const form = useForm({
    defaultValues: prodotto
      ? { nome: prodotto.nome, tipoPacchetto: prodotto.tipoPacchetto, prezzo: prodotto.prezzo, aliquotaIva: prodotto.aliquotaIva, attivo: prodotto.attivo, componenti: prodotto.componenti.map(c => ({ ...c })), richiedeBollo: prodotto.richiedeBollo, bolloDigitale: prodotto.bolloDigitale, destinatariStaffIds: prodotto.destinatariStaff }
      : vuoto(),
    validators: {
      onSubmit: ({ value }) => validaProdotto(value),
    },
    // destinatari non leggibili (403): null = il Backend lascia i collegamenti invariati
    onSubmit: ({ value }) => salva.mutate({ ...value, destinatariStaffIds: destinatari.isError ? null : value.destinatariStaffIds }),
  })

  // Un solo livello (regola del Backend): un componente non può diventare bundle e un bundle non può essere componente.
  const eComponente = !!id && prodotti.some(p => p.componenti.some(c => c.prodottoId === id))
  const scelgibili = prodotti.filter(p => p.id !== id && !p.componenti.length)

  return (
    <form onSubmit={e => { e.preventDefault(); void form.handleSubmit() }} className="flex min-w-0 flex-col gap-4">
      <DialogHeader><DialogTitle>{id ? 'Modifica prodotto' : 'Nuovo prodotto'}</DialogTitle></DialogHeader>
      {prodotto?.daCrm && <Alert><AlertDescription>Prodotto importato dal CRM: un nuovo import sovrascrive le modifiche fatte qui.</AlertDescription></Alert>}
      <form.Subscribe selector={s => s.errorMap.onSubmit}>
        {err => (err || salva.error) && <Alert variant="destructive"><AlertDescription>{String(err ?? salva.error?.message)}</AlertDescription></Alert>}
      </form.Subscribe>

      <form.Field name="nome">
        {f => (
          <div className="grid gap-1.5">
            <Label htmlFor="p-nome">Nome *</Label>
            <Input id="p-nome" value={f.state.value} onChange={e => f.handleChange(e.target.value)} maxLength={200} required />
          </div>
        )}
      </form.Field>
      <form.Field name="tipoPacchetto">
        {f => (
          <div className="grid gap-1.5">
            <Label>Tipo pacchetto</Label>
            <Select items={opzioniTipo} value={f.state.value} onValueChange={v => f.handleChange(v ?? null)}>
              <SelectTrigger className="w-full" aria-label="Tipo pacchetto"><SelectValue /></SelectTrigger>
              <SelectContent>{opzioniTipo.map(o => <SelectItem key={o.value ?? 'nessuno'} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
            </Select>
          </div>
        )}
      </form.Field>
      <div className="grid grid-cols-2 gap-4">
        <form.Field name="prezzo">
          {f => (
            <div className="grid gap-1.5">
              <Label htmlFor="p-prezzo">Prezzo (€, IVA esclusa) *</Label>
              <CampoNumero id="p-prezzo" min={0} step={1} decimali={2} value={f.state.value} onChange={f.handleChange} />
            </div>
          )}
        </form.Field>
        <form.Field name="aliquotaIva">
          {f => (
            <div className="grid gap-1.5">
              <Label htmlFor="p-iva">Aliquota IVA (%) *</Label>
              <CampoNumero id="p-iva" min={0} max={100} step={1} decimali={2} value={f.state.value} onChange={f.handleChange} />
            </div>
          )}
        </form.Field>
      </div>
      <form.Field name="attivo">
        {f => <Label className="font-normal"><Switch checked={f.state.value} onCheckedChange={f.handleChange} />{f.state.value ? 'Attivo' : 'Disattivo'}</Label>}
      </form.Field>
      <div className="flex flex-wrap gap-6">
        <form.Field name="richiedeBollo">
          {f => <Label className="font-normal"><Checkbox checked={f.state.value} onCheckedChange={f.handleChange} />Aggiunge il Bollo Digitale</Label>}
        </form.Field>
        <form.Field name="bolloDigitale">
          {f => <Label className="font-normal"><Checkbox checked={f.state.value} onCheckedChange={f.handleChange} />È il Bollo Digitale</Label>}
        </form.Field>
      </div>

      <div className="grid gap-2">
        <Label>Componenti del bundle</Label>
        {eComponente
          ? <p className="text-xs text-muted-foreground">Questo prodotto è componente di un bundle: non può essere a sua volta un bundle.</p>
          : (
            <form.Field name="componenti" mode="array">
              {campo => (
                <>
                  {!campo.state.value.length && <p className="text-xs text-muted-foreground">Nessun componente: è un prodotto singolo. Aggiungi dei componenti per farne un bundle.</p>}
                  {campo.state.value.map((c, i) => {
                    const opzioni = scelgibili.map(p => ({ value: p.id, label: `${p.nome} (${euro(p.prezzo)})` }))
                    return (
                      <div key={i} className="flex items-center gap-2">
                        <form.Field name={`componenti[${i}].prodottoId`}>
                          {f => (
                            // si cerca scrivendo, come il filterable di Element
                            <Combobox
                              items={opzioni} value={opzioni.find(o => o.value === f.state.value) ?? null}
                              onValueChange={o => f.handleChange(o?.value ?? '')}
                              itemToStringLabel={o => o.label} isItemEqualToValue={(a, b) => a.value === b.value}
                            >
                              <ComboboxInput placeholder="Cerca un prodotto" className="min-w-0 flex-1" aria-label="Prodotto" />
                              <ComboboxContent>
                                <ComboboxEmpty>Nessun prodotto trovato.</ComboboxEmpty>
                                <ComboboxList>
                                  {(o: (typeof opzioni)[number]) => (
                                    // un prodotto già scelto in un'altra riga non si può ripetere
                                    <ComboboxItem key={o.value} value={o} disabled={o.value !== c.prodottoId && campo.state.value.some(x => x.prodottoId === o.value)}>{o.label}</ComboboxItem>
                                  )}
                                </ComboboxList>
                              </ComboboxContent>
                            </Combobox>
                          )}
                        </form.Field>
                        <form.Field name={`componenti[${i}].quantita`}>
                          {f => <CampoNumero min={1} className="w-28" aria-label="Quantità" value={f.state.value} onChange={f.handleChange} />}
                        </form.Field>
                        <Button type="button" variant="ghost" size="icon" aria-label="Togli componente" onClick={() => campo.removeValue(i)}><Trash2 /></Button>
                      </div>
                    )
                  })}
                  <div><Button type="button" size="sm" variant="outline" onClick={() => campo.pushValue({ prodottoId: '', quantita: 1 })}><Plus />Aggiungi componente</Button></div>
                </>
              )}
            </form.Field>
          )}
        {!eComponente && (
          <form.Subscribe selector={s => [s.values.componenti, s.values.prezzo] as const}>
            {([componenti, prezzo]) => {
              if (!componenti.length) return null
              const valore = valoreComponenti(componenti, perId)
              const risparmio = valore - (Number.isFinite(prezzo) ? prezzo : 0)
              return (
                <div className="flex flex-wrap items-center gap-2 text-sm">
                  Componenti a prezzo pieno: <strong>{euro(valore)}</strong> · prezzo bundle: <strong>{euro(Number.isFinite(prezzo) ? prezzo : 0)}</strong>
                  {risparmio > 0 && <Badge variant="outline" className="border-emerald-500/50 text-emerald-700 dark:text-emerald-300">risparmio {euro(risparmio)} ({Math.round(risparmio / valore * 100)}%)</Badge>}
                  {risparmio < 0 && <Badge variant="destructive">costa {euro(-risparmio)} più dei componenti</Badge>}
                </div>
              )
            }}
          </form.Subscribe>
        )}
      </div>

      <div className="grid gap-2">
        <Label>Notifica a</Label>
        {destinatari.isError
          ? <p className="text-xs text-muted-foreground">Destinatari non disponibili</p>
          : (
            <form.Field name="destinatariStaffIds">
              {f => {
                const scelti = f.state.value ?? []
                // attivi, più i disattivati ancora collegati a questo pacchetto
                const visibili = (destinatari.data ?? []).filter(d => d.attivo || scelti.includes(d.id))
                return (
                  <>
                    {!visibili.length && <p className="text-xs text-muted-foreground">{destinatari.isPending ? 'Caricamento…' : 'Nessun destinatario: creali dalla pagina Destinatari staff.'}</p>}
                    {visibili.map(d => (
                      <Label key={d.id} className="font-normal">
                        <Checkbox checked={scelti.includes(d.id)} onCheckedChange={c => f.handleChange(c ? [...scelti, d.id] : scelti.filter(x => x !== d.id))} />
                        {d.nome} ({d.email}){!d.attivo && ' (disattivato)'}
                      </Label>
                    ))}
                  </>
                )
              }}
            </form.Field>
          )}
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" disabled={salva.isPending} onClick={onChiudi}>Annulla</Button>
        <Button type="submit" disabled={salva.isPending}>Salva</Button>
      </DialogFooter>
    </form>
  )
}
