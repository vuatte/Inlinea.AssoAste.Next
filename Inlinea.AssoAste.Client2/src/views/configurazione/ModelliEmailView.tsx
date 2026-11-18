import { useQuery } from '@tanstack/react-query'
import { Link, useNavigate } from '@tanstack/react-router'
import { LoaderCircle } from 'lucide-react'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { elencoModelli, type AreaEmail } from '@/lib/modelliEmail'

const aree: { area: AreaEmail; titolo: string }[] = [
  { area: 'Richieste', titolo: 'Gestione richieste' },
  { area: 'Firma', titolo: 'Firma e riconoscimento' },
  { area: 'Sito', titolo: 'Sito (attive quando il sito userà il nuovo Backend)' },
]
const data = (d: string | null) => (d ? new Date(d).toLocaleString('it-IT', { dateStyle: 'short', timeStyle: 'short' }) : '')

export function ModelliEmailView() {
  const navigate = useNavigate()
  const modelli = useQuery({ queryKey: ['modelli-email'], queryFn: elencoModelli })
  const gruppi = aree.map(a => ({ ...a, righe: (modelli.data ?? []).filter(m => m.area === a.area) })).filter(g => g.righe.length)

  return (
    <div className="max-w-6xl space-y-4">
      <div>
        <h1 className="text-2xl font-semibold">Modelli email</h1>
        <p className="text-muted-foreground">Testi, destinatari e allegati delle email inviate dal sistema. Clicca un modello per modificarlo.</p>
      </div>
      {modelli.isError && (
        <Alert variant="destructive">
          <AlertDescription className="flex items-center gap-3">
            {modelli.error.message}
            <Button size="sm" variant="outline" onClick={() => modelli.refetch()}>Riprova</Button>
          </AlertDescription>
        </Alert>
      )}
      {modelli.isPending && <LoaderCircle className="mx-auto mt-10 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />}

      {gruppi.map(g => (
        <section key={g.area} className="space-y-2">
          <h2 className="font-semibold">{g.titolo}</h2>
          <div className="rounded-lg border">
            <Table>
              <TableHeader>
                <TableRow><TableHead>Modello</TableHead><TableHead className="w-48">Stato</TableHead><TableHead className="w-56">Ultima modifica</TableHead></TableRow>
              </TableHeader>
              <TableBody>
                {g.righe.map(m => (
                  <TableRow key={m.codice} className="cursor-pointer" onClick={() => navigate({ to: '/configurazione/modelli-email/$codice', params: { codice: m.codice } })}>
                    <TableCell className="whitespace-normal">
                      {/* il link rende la riga raggiungibile da tastiera */}
                      <Link to="/configurazione/modelli-email/$codice" params={{ codice: m.codice }} className="font-semibold hover:underline" onClick={e => e.stopPropagation()}>{m.nome}</Link>
                      <div className="text-sm text-muted-foreground">{m.descrizione}</div>
                    </TableCell>
                    <TableCell>
                      <span className="flex flex-wrap gap-1">
                        {!m.attivo && <Badge variant="secondary">Disattivato</Badge>}
                        {m.modificato && <Badge className="bg-amber-500/15 text-amber-700 dark:text-amber-300">Modificato</Badge>}
                        {m.attivo && !m.modificato && <Badge className="bg-emerald-500/15 text-emerald-700 dark:text-emerald-300">Originale</Badge>}
                      </span>
                    </TableCell>
                    <TableCell>
                      {m.modificatoIl && <>{data(m.modificatoIl)}<br /><small className="text-muted-foreground">{m.modificatoDa}</small></>}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
        </section>
      ))}
    </div>
  )
}
