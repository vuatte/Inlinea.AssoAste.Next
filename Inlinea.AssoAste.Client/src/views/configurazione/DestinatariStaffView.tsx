import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { createColumnHelper, tableFeatures, useTable } from '@tanstack/react-table'
import { Plus } from 'lucide-react'
import { api } from '@/api'
import { destinatariStaffQuery, type DestinatarioStaff } from '@/lib/destinatariStaff'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent } from '@/components/ui/card'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Switch } from '@/components/ui/switch'
import { DataTable } from '@/components/DataTable'
import { conferma } from '@/components/conferma'

const features = tableFeatures({})
const col = createColumnHelper<typeof features, DestinatarioStaff>()
const colonne = col.columns([
  col.accessor('nome', { header: 'Nome' }),
  col.accessor('email', { header: 'Email' }),
  col.accessor('attivo', {
    header: 'Attivo',
    cell: c => <Badge variant={c.getValue() ? 'default' : 'secondary'}>{c.getValue() ? 'Attivo' : 'Disattivo'}</Badge>,
  }),
  col.accessor('pacchetti', { header: () => <div className="text-right">Pacchetti</div>, cell: c => <div className="text-right">{c.getValue()}</div> }),
])

type Selezione = { destinatario: DestinatarioStaff | null } // null = nuovo

export function DestinatariStaffView() {
  const elenco = useQuery(destinatariStaffQuery)
  const queryClient = useQueryClient()
  const [sel, setSel] = useState<Selezione | null>(null)
  const table = useTable({ features, columns: colonne, data: elenco.data ?? [] })

  const elimina = useMutation({
    mutationFn: (id: string) => api(`/api/destinatari-staff/${id}`, { method: 'DELETE' }),
    // anche i pacchetti: l'elenco dei destinatari collegati è cambiato
    onSuccess: () => Promise.all([queryClient.invalidateQueries({ queryKey: destinatariStaffQuery.queryKey }), queryClient.invalidateQueries({ queryKey: ['prodotti'] })]),
  })

  async function chiediElimina(d: DestinatarioStaff) {
    const testo = d.pacchetti > 0 ? `È usato da ${d.pacchetti} pacchetti: verrà tolto anche da quelli.` : 'Il destinatario verrà eliminato.'
    if (await conferma({ titolo: `Elimina ${d.nome}`, testo, conferma: 'Elimina', pericolosa: true })) elimina.mutate(d.id)
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <h1 className="text-2xl font-semibold">Destinatari staff</h1>
        <Button disabled={elenco.isPending} onClick={() => setSel({ destinatario: null })}><Plus />Nuovo destinatario</Button>
      </div>
      <p className="text-muted-foreground">Indirizzi dello staff che ricevono la notifica quando un cliente compra un pacchetto. Si collegano ai pacchetti dalla pagina Prodotti.</p>

      {elenco.isError && <Alert variant="destructive"><AlertDescription>{elenco.error.message}</AlertDescription></Alert>}
      {elimina.isError && <Alert variant="destructive"><AlertDescription>{elimina.error.message}</AlertDescription></Alert>}

      <Card>
        <CardContent>
          <DataTable
            table={table} caricamento={elenco.isPending} vuoto="Nessun destinatario."
            onRiga={destinatario => setSel({ destinatario })}
            azioni={d => (
              <div className="flex gap-2">
                <Button size="sm" variant="outline" onClick={() => setSel({ destinatario: d })}>Modifica</Button>
                <Button size="sm" variant="outline" disabled={elimina.isPending} onClick={() => void chiediElimina(d)}>Elimina</Button>
              </div>
            )}
          />
        </CardContent>
      </Card>

      <Dialog open={!!sel} onOpenChange={o => !o && setSel(null)}>
        <DialogContent>
          {/* key: ogni apertura riparte dai valori del destinatario scelto */}
          {sel && <ModuloDestinatario key={sel.destinatario?.id ?? 'nuovo'} destinatario={sel.destinatario} onChiudi={() => setSel(null)} />}
        </DialogContent>
      </Dialog>
    </div>
  )
}

function ModuloDestinatario({ destinatario, onChiudi }: { destinatario: DestinatarioStaff | null; onChiudi: () => void }) {
  const queryClient = useQueryClient()
  const id = destinatario?.id ?? null
  const [nome, setNome] = useState(destinatario?.nome ?? '')
  const [email, setEmail] = useState(destinatario?.email ?? '')
  const [attivo, setAttivo] = useState(destinatario?.attivo ?? true)
  const salva = useMutation({
    mutationFn: () => api(id ? `/api/destinatari-staff/${id}` : '/api/destinatari-staff', { method: id ? 'PUT' : 'POST', body: JSON.stringify({ nome: nome.trim(), email: email.trim(), attivo }) }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: destinatariStaffQuery.queryKey })
      onChiudi()
    },
  })

  return (
    <form onSubmit={e => { e.preventDefault(); salva.mutate() }} className="flex min-w-0 flex-col gap-4">
      <DialogHeader><DialogTitle>{id ? 'Modifica destinatario' : 'Nuovo destinatario'}</DialogTitle></DialogHeader>
      {salva.isError && <Alert variant="destructive"><AlertDescription>{salva.error.message}</AlertDescription></Alert>}
      <div className="grid gap-1.5">
        <Label htmlFor="d-nome">Nome *</Label>
        <Input id="d-nome" value={nome} onChange={e => setNome(e.target.value)} maxLength={200} required />
      </div>
      <div className="grid gap-1.5">
        <Label htmlFor="d-email">Email *</Label>
        <Input id="d-email" type="email" value={email} onChange={e => setEmail(e.target.value)} maxLength={254} required />
      </div>
      <Label className="font-normal"><Switch checked={attivo} onCheckedChange={setAttivo} />{attivo ? 'Attivo' : 'Disattivo'}</Label>
      <DialogFooter>
        <Button type="button" variant="outline" disabled={salva.isPending} onClick={onChiudi}>Annulla</Button>
        <Button type="submit" disabled={salva.isPending || !nome.trim() || !email.trim()}>Salva</Button>
      </DialogFooter>
    </form>
  )
}
