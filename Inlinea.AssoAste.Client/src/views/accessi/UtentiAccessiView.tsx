import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useRouter } from '@tanstack/react-router'
import { useForm } from '@tanstack/react-form'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { Info, Plus } from 'lucide-react'
import { api, impersona, type RuoloAccesso, type UtenteAccesso } from '@/api'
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
import { Switch } from '@/components/ui/switch'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { dopoCambioUtente, meQuery, usePermessi } from '@/lib/auth'

const dataOra = (s: string | null) => (s ? new Date(s).toLocaleString('it-IT') : '—')
const msg = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)
const json = (method: string, body: unknown) => ({ method, body: JSON.stringify(body) })

const features = tableFeatures({})
const col = createColumnHelper<typeof features, UtenteAccesso>()
const NESSUNO: UtenteAccesso[] = []

/** Dati vivi per le celle, passati come meta della tabella: le colonne restano a livello di modulo (input stabili). */
type Azioni = {
  ruoli: RuoloAccesso[]; salvando: boolean; puoImpersonare: boolean; impersonando: boolean
  eMio: (u: UtenteAccesso) => boolean
  cambiaAttivo: (u: UtenteAccesso, attivo: boolean) => void
  apriRuoli: (u: UtenteAccesso) => void
  visualizzaCome: (u: UtenteAccesso) => void
}
const az = (c: { table: { options: { meta?: unknown } } }) => c.table.options.meta as Azioni

const colonne = col.columns([
  col.accessor('account', { header: 'Account' }),
  col.accessor('nomeVisualizzato', { header: 'Nome', cell: c => c.getValue() || '—' }),
  col.accessor('ruoloIds', {
    header: 'Ruoli',
    cell: c => c.getValue().length
      ? <span className="flex flex-wrap gap-1">{c.getValue().map(id => <Badge key={id} variant="secondary">{az(c).ruoli.find(r => r.id === id)?.nome ?? id}</Badge>)}</span>
      : '—',
  }),
  col.accessor('attivo', {
    header: 'Attivo',
    cell: c => <Switch checked={c.getValue()} disabled={az(c).salvando} aria-label={`Attivo: ${c.row.original.account}`} onCheckedChange={v => az(c).cambiaAttivo(c.row.original, v)} />,
  }),
  col.accessor('ultimoAccesso', { header: 'Ultimo accesso', cell: c => dataOra(c.getValue()) }),
  col.display({
    id: 'azioni',
    cell: c => {
      const u = c.row.original
      const azioni = az(c)
      return (
        <span className="flex justify-end gap-2">
          <Button size="sm" variant="outline" disabled={azioni.salvando} onClick={() => azioni.apriRuoli(u)}>Modifica ruoli</Button>
          {azioni.puoImpersonare && (
            <Button size="sm" variant="outline" disabled={azioni.salvando || azioni.impersonando || azioni.eMio(u) || !u.attivo} onClick={() => azioni.visualizzaCome(u)}>Visualizza come</Button>
          )}
        </span>
      )
    },
  }),
])

export function UtentiAccessiView() {
  const queryClient = useQueryClient()
  const router = useRouter()
  const can = usePermessi()
  const me = useQuery(meQuery).data
  const utenti = useQuery({ queryKey: ['accessi', 'utenti'], queryFn: () => api<UtenteAccesso[]>('/api/accessi/utenti') })
  const ruoli = useQuery({ queryKey: ['accessi', 'ruoli'], queryFn: () => api<RuoloAccesso[]>('/api/accessi/ruoli') })
  const [salvando, setSalvando] = useState(false)
  const [erroreAzione, setErroreAzione] = useState('')
  const [utenteSel, setUtenteSel] = useState<UtenteAccesso | null>(null)
  const [preAperto, setPreAperto] = useState(false)

  const eMio = (u: { account: string }) => u.account.toLowerCase() === me?.account.toLowerCase()

  /** Dopo una modifica: si rilegge l'elenco; se riguarda l'utente corrente si aggiorna il profilo e si rivaluta la guardia (può perdere la pagina). */
  async function dopoModifica(u: { account: string }) {
    await queryClient.invalidateQueries({ queryKey: ['accessi'] })
    if (eMio(u)) {
      await queryClient.invalidateQueries({ queryKey: meQuery.queryKey })
      await router.invalidate()
    }
  }

  async function cambiaAttivo(u: UtenteAccesso, attivo: boolean) {
    if (salvando) return
    setErroreAzione('')
    if (!attivo && !(await conferma({
      titolo: 'Conferma',
      testo: eMio(u) ? 'Stai per disattivare te stesso: perderai l\'accesso al back-office. Continuare?' : `Disattivare l'utente ${u.account}? Non potrà più accedere.`,
      conferma: 'Disattiva',
      pericolosa: true,
    }))) return
    setSalvando(true)
    try {
      await api(`/api/accessi/utenti/${u.id}/attivo`, json('PUT', { attivo }))
      await dopoModifica(u)
    } catch (e) { setErroreAzione(msg(e, 'Errore di salvataggio.')) } finally { setSalvando(false) }
  }

  async function visualizzaCome(u: UtenteAccesso) {
    if (salvando) return
    setErroreAzione('')
    if (!(await conferma({
      titolo: 'Visualizza come',
      testo: `Stai per visualizzare il back-office come ${u.nomeVisualizzato || u.account}. Vedrai ciò che vede lui e le azioni di scrittura che esegui risulteranno fatte da questo utente (saranno comunque registrate a tuo nome nel log). Continuare?`,
      conferma: 'Visualizza come',
    }))) return
    setSalvando(true)
    try {
      await impersona(u.account) // se fallisce il token resta quello corrente
      await dopoCambioUtente(queryClient, router) // al successo il profilo cambia e la pagina viene lasciata
    } catch (e) { setErroreAzione(msg(e, 'Impossibile visualizzare come questo utente.')) } finally { setSalvando(false) }
  }

  const azioni: Azioni = {
    ruoli: ruoli.data ?? [], salvando, puoImpersonare: can('accessi.impersona'), impersonando: !!me?.impersonatoDa,
    eMio, cambiaAttivo, apriRuoli: setUtenteSel, visualizzaCome,
  }
  const table = useTable({ features, columns: colonne, data: utenti.data ?? NESSUNO, meta: azioni })
  const caricamento = utenti.isPending || ruoli.isPending
  const errore = utenti.error ?? ruoli.error

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Utenti e accessi</h1>
        <Button disabled={caricamento} onClick={() => setPreAperto(true)}><Plus />Preautorizza account</Button>
      </div>

      <Alert><Info /><AlertDescription>Le modifiche a ruoli e permessi valgono entro circa un minuto (cache dei permessi).</AlertDescription></Alert>
      {errore && <Alert variant="destructive"><AlertDescription>{errore.message}</AlertDescription></Alert>}
      {erroreAzione && (
        <Alert variant="destructive">
          <AlertDescription className="flex items-center justify-between gap-2">
            {erroreAzione}
            <Button size="sm" variant="ghost" onClick={() => setErroreAzione('')}>Chiudi</Button>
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
              ? Array.from({ length: 5 }, (_, i) => <TableRow key={i}><TableCell colSpan={colonne.length}><Skeleton className="h-5 w-full" /></TableCell></TableRow>)
              : table.getRowModel().rows.length === 0
                ? <TableRow><TableCell colSpan={colonne.length} className="h-24 text-center text-muted-foreground">Nessun utente.</TableCell></TableRow>
                : table.getRowModel().rows.map(r => (
                  <TableRow key={r.id}>{r.getAllCells().map(c => <TableCell key={c.id} className="whitespace-normal"><table.FlexRender cell={c} /></TableCell>)}</TableRow>
                ))}
          </TableBody>
        </Table>
      </Card>

      {utenteSel && (
        <RuoliUtente
          key={utenteSel.id} utente={utenteSel} ruoli={ruoli.data ?? []} mio={eMio(utenteSel)}
          onChiudi={() => setUtenteSel(null)} onSalvato={() => dopoModifica(utenteSel)}
        />
      )}
      {preAperto && <Preautorizza ruoli={ruoli.data ?? []} onChiudi={() => setPreAperto(false)} onSalvato={() => queryClient.invalidateQueries({ queryKey: ['accessi'] })} />}
    </div>
  )
}

function ElencoRuoli({ ruoli, valore, onChange }: { ruoli: RuoloAccesso[]; valore: string[]; onChange: (v: string[]) => void }) {
  return (
    <div className="flex flex-col gap-2">
      {ruoli.map(r => (
        <Label key={r.id} className="font-normal">
          <Checkbox checked={valore.includes(r.id)} onCheckedChange={on => onChange(on ? [...valore, r.id] : valore.filter(x => x !== r.id))} />
          {r.nome}
        </Label>
      ))}
    </div>
  )
}

function RuoliUtente({ utente, ruoli, mio, onChiudi, onSalvato }: { utente: UtenteAccesso; ruoli: RuoloAccesso[]; mio: boolean; onChiudi: () => void; onSalvato: () => Promise<void> }) {
  const [errore, setErrore] = useState('')
  const form = useForm({
    defaultValues: { ruoloIds: [...utente.ruoloIds] },
    onSubmit: async ({ value }) => {
      setErrore('')
      try {
        await api(`/api/accessi/utenti/${utente.id}/ruoli`, json('PUT', value))
        onChiudi()
        await onSalvato()
      } catch (e) { setErrore(msg(e, 'Errore di salvataggio.')) }
    },
  })
  return (
    <Dialog open onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-md">
        <form onSubmit={e => { e.preventDefault(); void form.handleSubmit() }} className="space-y-4">
          <DialogHeader><DialogTitle>Ruoli di {utente.account}</DialogTitle></DialogHeader>
          {mio && <Alert><AlertDescription>Stai modificando i tuoi stessi ruoli: potresti perdere l'accesso a questa sezione.</AlertDescription></Alert>}
          {errore && <Alert variant="destructive"><AlertDescription>{errore}</AlertDescription></Alert>}
          <form.Field name="ruoloIds">{f => <ElencoRuoli ruoli={ruoli} valore={f.state.value} onChange={f.handleChange} />}</form.Field>
          <form.Subscribe selector={s => s.isSubmitting}>
            {invio => (
              <DialogFooter>
                <Button type="button" variant="outline" disabled={invio} onClick={onChiudi}>Annulla</Button>
                <Button type="submit" disabled={invio}>Salva</Button>
              </DialogFooter>
            )}
          </form.Subscribe>
        </form>
      </DialogContent>
    </Dialog>
  )
}

function Preautorizza({ ruoli, onChiudi, onSalvato }: { ruoli: RuoloAccesso[]; onChiudi: () => void; onSalvato: () => Promise<void> }) {
  const [errore, setErrore] = useState('')
  const form = useForm({
    // default: ruolo di sistema "User", se presente
    defaultValues: { account: '', ruoloIds: ruoli.filter(r => r.sistema && r.nome === 'User').map(r => r.id) },
    onSubmit: async ({ value }) => {
      setErrore('')
      try {
        await api('/api/accessi/utenti', json('POST', { account: value.account.trim(), ruoloIds: value.ruoloIds }))
        onChiudi()
        await onSalvato()
      } catch (e) { setErrore(msg(e, 'Errore di salvataggio.')) }
    },
  })
  return (
    <Dialog open onOpenChange={o => !o && onChiudi()}>
      <DialogContent className="sm:max-w-md">
        <form onSubmit={e => { e.preventDefault(); void form.handleSubmit() }} className="space-y-4">
          <DialogHeader><DialogTitle>Preautorizza account</DialogTitle></DialogHeader>
          {errore && <Alert variant="destructive"><AlertDescription>{errore}</AlertDescription></Alert>}
          <form.Field name="account" validators={{ onSubmit: ({ value }) => (value.trim() ? undefined : 'Account obbligatorio.') }}>
            {f => (
              <div className="space-y-2">
                <Label htmlFor="account">Account (DOMINIO\utente)</Label>
                <Input id="account" placeholder="DOMINIO\utente" value={f.state.value} onChange={e => f.handleChange(e.target.value)} onBlur={f.handleBlur} aria-invalid={!!f.state.meta.errors.length} />
                {f.state.meta.errors.length > 0 && <p className="text-sm text-destructive">{f.state.meta.errors.join(' ')}</p>}
                {/* il Backend richiede solo un account non vuoto; il formato DOMINIO\utente è solo un avviso, non blocca */}
                {f.state.value.trim() && !/^[^\\\s]+\\[^\\\s]+$/.test(f.state.value.trim()) && <p className="text-sm text-amber-600">Formato atteso: DOMINIO\utente.</p>}
              </div>
            )}
          </form.Field>
          <div className="space-y-2">
            <Label>Ruoli</Label>
            <form.Field name="ruoloIds">{f => <ElencoRuoli ruoli={ruoli} valore={f.state.value} onChange={f.handleChange} />}</form.Field>
          </div>
          <form.Subscribe selector={s => s.isSubmitting}>
            {invio => (
              <DialogFooter>
                <Button type="button" variant="outline" disabled={invio} onClick={onChiudi}>Annulla</Button>
                <Button type="submit" disabled={invio}>Preautorizza</Button>
              </DialogFooter>
            )}
          </form.Subscribe>
        </form>
      </DialogContent>
    </Dialog>
  )
}
