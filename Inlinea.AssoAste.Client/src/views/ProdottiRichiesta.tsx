import { useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Pencil, Trash2 } from 'lucide-react'
import { api, type Dettaglio } from '@/api'
import { conferma } from '@/components/conferma'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { euro } from '@/lib/formato'
import type { Scrittura } from './RichiestaView'

type Riga = Dettaglio['righe'][number]
/** riga null = sconto sull'intera richiesta. */
type Modifica = { riga: Riga | null }

const perc = (n: number) => `${n.toLocaleString('it-IT')}%`

/** Si può sempre modificare, ma se contratto o pagamento riportano già il totale attuale lo staff deve saperlo prima. */
function avviso(d: Dettaglio) {
  if (d.pagamento === 'Pagato') return "La richiesta risulta già pagata: il nuovo totale non corrisponderà all'importo incassato."
  if (d.contratto === 'Firmato') return 'Il contratto è già firmato con il totale attuale: per il nuovo totale va reinviato.'
  if (d.contratto === 'Inviato') return 'Il contratto inviato riporta il totale attuale: andrà reinviato.'
  return null
}

/** Prodotti della richiesta con sconti e totali; con richieste.gestisci lo staff aggiunge, rimuove e cambia prezzi e sconti (tutto in timeline). */
export function ProdottiRichiesta({ id, d, gestisce, scrivi }: { id: string; d: Dettaglio; gestisce: boolean; scrivi: Scrittura }) {
  const prodotti = useQuery({
    queryKey: ['incidenti', 'prodotti'], enabled: gestisce,
    queryFn: () => api<{ id: string; nome: string; prezzo: number }[]>('/incidenti/prodotti'),
  })
  const opzioni = (prodotti.data ?? []).map(p => ({ value: p.id, label: `${p.nome} (${euro(p.prezzo)})` }))
  const [nuovo, setNuovo] = useState<string | null>(null)
  const [modifica, setModifica] = useState<Modifica | null>(null)
  const [prezzo, setPrezzo] = useState('')
  const [sconto, setSconto] = useState('')
  const t = d.totali

  /** Chiede conferma (domanda e/o avviso) e scrive; true se è andata. */
  async function salva(path: string, body: unknown, method: 'POST' | 'PUT' | 'DELETE', domanda?: string) {
    const a = avviso(d)
    if ((domanda || a) && !(await conferma({
      titolo: 'Prodotti della richiesta', testo: domanda ?? 'Continuare con la modifica?', avviso: a, conferma: 'Continua', pericolosa: method === 'DELETE',
    }))) return false
    return scrivi.mutateAsync({ path, body, method }).then(() => true, () => false)
  }

  function apri(m: Modifica) {
    scrivi.reset()
    setModifica(m)
    setPrezzo(m.riga ? String(m.riga.prezzo) : '')
    setSconto(String(m.riga ? m.riga.sconto : t.sconto))
  }

  async function salvaModifica() {
    if (!modifica) return
    const ok = modifica.riga
      ? await salva(`/incidenti/${id}/righe/${modifica.riga.id}`, { prezzo: Number(prezzo), sconto: Number(sconto) }, 'PUT')
      : await salva(`/incidenti/${id}/sconto`, { sconto: Number(sconto) }, 'PUT')
    if (ok) setModifica(null)
  }

  const totale = (label: string, valore: number, forte = false, azione?: ReactNode) => (
    <TableRow key={label}>
      <TableCell colSpan={5} className={forte ? 'text-right' : 'text-right font-normal text-muted-foreground'}>{label}</TableCell>
      <TableCell className="text-right">{euro(valore)}</TableCell>
      {gestisce && <TableCell className="text-right">{azione}</TableCell>}
    </TableRow>
  )

  return (
    <>
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Prodotto</TableHead><TableHead className="text-right">Q.tà</TableHead><TableHead className="text-right">Prezzo</TableHead>
            <TableHead className="text-right">Sconto</TableHead><TableHead className="text-right">IVA</TableHead><TableHead className="text-right">Importo</TableHead>
            {gestisce && <TableHead className="w-20"><span className="sr-only">Azioni</span></TableHead>}
          </TableRow>
        </TableHeader>
        <TableBody>
          {d.righe.length === 0 && <TableRow><TableCell colSpan={gestisce ? 7 : 6} className="text-center text-muted-foreground">Nessun prodotto.</TableCell></TableRow>}
          {d.righe.map(r => (
            <TableRow key={r.id}>
              <TableCell>{r.nome}</TableCell><TableCell className="text-right">{r.quantita}</TableCell><TableCell className="text-right">{euro(r.prezzo)}</TableCell>
              <TableCell className="text-right">{r.sconto ? perc(r.sconto) : '—'}</TableCell><TableCell className="text-right">{perc(r.aliquotaIva)}</TableCell>
              <TableCell className="text-right">{euro(r.importo)}</TableCell>
              {gestisce && (
                <TableCell className="text-right whitespace-nowrap">
                  <Button size="icon-sm" variant="ghost" aria-label={`Modifica ${r.nome}`} disabled={scrivi.isPending} onClick={() => apri({ riga: r })}><Pencil /></Button>
                  <Button size="icon-sm" variant="ghost" aria-label={`Rimuovi ${r.nome}`} disabled={scrivi.isPending}
                    onClick={() => salva(`/incidenti/${id}/righe/${r.id}`, null, 'DELETE', `Rimuovere «${r.nome}» dalla richiesta?`)}><Trash2 /></Button>
                </TableCell>
              )}
            </TableRow>
          ))}
        </TableBody>
        {d.righe.length > 0 && (
          <TableFooter>
            {(t.sconto > 0 || gestisce) && totale('Sconto sulla richiesta', -t.sconto, false,
              <Button size="icon-sm" variant="ghost" aria-label="Modifica sconto sulla richiesta" disabled={scrivi.isPending} onClick={() => apri({ riga: null })}><Pencil /></Button>)}
            {totale('Imponibile', t.imponibile)}
            {totale('IVA', t.iva)}
            {totale('Totale', t.totale, true)}
          </TableFooter>
        )}
      </Table>

      {gestisce && (
        <div className="mt-3 flex gap-2">
          <Select items={opzioni} value={nuovo} onValueChange={v => setNuovo(v)}>
            <SelectTrigger className="min-w-0 flex-1" aria-label="Prodotto da aggiungere"><SelectValue placeholder="Prodotto da aggiungere" /></SelectTrigger>
            <SelectContent>{opzioni.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
          </Select>
          <Button disabled={scrivi.isPending || nuovo === null}
            onClick={async () => { if (nuovo && await salva(`/incidenti/${id}/righe`, { prodottoId: nuovo }, 'POST')) setNuovo(null) }}>Aggiungi</Button>
        </div>
      )}

      <Dialog open={!!modifica} onOpenChange={o => !o && setModifica(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{modifica?.riga ? modifica.riga.nome : 'Sconto sulla richiesta'}</DialogTitle>
            <DialogDescription>
              {modifica?.riga ? 'Prezzo IVA esclusa e sconto in percentuale sulla riga.' : "Importo in euro (IVA esclusa) tolto dall'imponibile dei prodotti."} La modifica viene registrata in timeline.
            </DialogDescription>
          </DialogHeader>
          <form className="space-y-3" onSubmit={e => { e.preventDefault(); void salvaModifica() }}>
            {modifica?.riga && (
              <div className="space-y-1.5">
                <Label htmlFor="riga-prezzo">Prezzo (€)</Label>
                <Input id="riga-prezzo" type="number" min={0} step="0.01" required value={prezzo} onChange={e => setPrezzo(e.target.value)} />
              </div>
            )}
            <div className="space-y-1.5">
              <Label htmlFor="riga-sconto">{modifica?.riga ? 'Sconto (%)' : 'Sconto (€)'}</Label>
              <Input id="riga-sconto" type="number" min={0} max={modifica?.riga ? 100 : undefined} step="0.01" required value={sconto} onChange={e => setSconto(e.target.value)} />
            </div>
            {scrivi.error && <Alert variant="destructive"><AlertDescription>{scrivi.error.message}</AlertDescription></Alert>}
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setModifica(null)}>Annulla</Button>
              <Button type="submit" disabled={scrivi.isPending}>Salva</Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </>
  )
}
