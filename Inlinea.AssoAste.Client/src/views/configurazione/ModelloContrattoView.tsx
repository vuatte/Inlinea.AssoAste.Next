import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useBlocker } from '@tanstack/react-router'
import { toast } from 'sonner'
import { LoaderCircle } from 'lucide-react'
import { conferma } from '@/components/conferma'
import { EditorEmail, type EditorEmailApi } from '@/components/email/EditorEmail'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { anteprimaModelloContratto, apriPdf, leggiModelloContratto, ripristinaModelloContratto, salvaModelloContratto, type TestoContratto } from '@/lib/contratto'
import { dataOra } from '@/lib/formato'
import type { CampoEmail } from '@/lib/modelliEmail'

const messaggio = (e: unknown, alt: string) => (e instanceof Error ? e.message : alt)

/** Come nei modelli email: l'HTML trascinato è l'etichetta che l'editor riconosce. */
function trascina(e: React.DragEvent, c: CampoEmail) {
  e.dataTransfer.setData('text/html', `<span data-campo="${c.chiave}"></span>`)
  e.dataTransfer.setData('text/plain', `{{${c.chiave}}}`)
  e.dataTransfer.effectAllowed = 'copy'
}

export function ModelloContrattoView() {
  const queryClient = useQueryClient()
  const modello = useQuery({ queryKey: ['modello-contratto'], queryFn: leggiModelloContratto })
  const [corpo, setCorpo] = useState<string | null>(null)
  const [salvato, setSalvato] = useState('')
  const [anteprima, setAnteprima] = useState(false)
  const editor = useRef<EditorEmailApi>(null)
  const modificato = corpo !== null && corpo !== salvato

  function azzera(m: TestoContratto) {
    setCorpo(m.corpo)
    setSalvato(m.corpo)
  }
  // primo caricamento: stato iniziale impostato durante il render, come in ModelloEmailView
  if (modello.data && corpo === null) azzera(modello.data)

  async function ricarica() {
    azzera(await queryClient.fetchQuery({ queryKey: ['modello-contratto'], queryFn: leggiModelloContratto }))
  }

  useBlocker({
    shouldBlockFn: async () => !(await conferma({
      titolo: 'Modifiche non salvate', testo: 'Ci sono modifiche non salvate. Uscire comunque?', conferma: 'Esci senza salvare', pericolosa: true,
    })),
    enableBeforeUnload: () => modificato,
    disabled: !modificato,
  })

  const salva = useMutation({
    mutationFn: () => salvaModelloContratto(corpo!),
    onSuccess: async () => { toast.success('Modello del contratto salvato.'); await ricarica() },
  })

  async function ripristina() {
    if (!(await conferma({ titolo: 'Ripristina originale', testo: 'Il testo tornerà quello originale e le modifiche andranno perse.', conferma: 'Ripristina', pericolosa: true }))) return
    try { await ripristinaModelloContratto(); await ricarica(); toast.success('Testo originale ripristinato.') }
    catch (e) { toast.error(messaggio(e, 'Ripristino non riuscito.')) }
  }

  async function mostraAnteprima() {
    setAnteprima(true)
    try { apriPdf(await anteprimaModelloContratto(corpo!, null), 'Modulo Ordine (esempio).pdf') }
    catch (e) { toast.error(messaggio(e, 'Anteprima non riuscita.')) }
    finally { setAnteprima(false) }
  }

  const m = modello.data
  const campi = m?.campi ?? []
  const obbligatori = campi.filter(c => c.obbligatorio).map(c => c.etichetta)
  // Stesso controllo del Backend (che resta l'ultima parola): qui solo per avvisare subito e non far partire un salvataggio che verrebbe rifiutato.
  const mancanti = corpo === null ? [] : campi.filter(c => c.obbligatorio && !corpo.includes(`{{${c.chiave}}}`)).map(c => c.etichetta)

  return (
    <div className="max-w-350 space-y-4">
      {modello.isError && <Alert variant="destructive"><AlertDescription>{modello.error.message}</AlertDescription></Alert>}
      {modello.isPending && <LoaderCircle className="mx-auto mt-10 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />}

      {m && corpo !== null && (
        <>
          <div>
            <h1 className="text-2xl font-semibold">Modello del contratto</h1>
            <p className="text-muted-foreground">
              Il Modulo Ordine inviato al cliente in PDF per la firma. Logo, piè di pagina e margini sono fissi: qui si modifica il testo.
              {m.modificato && m.modificatoIl && <> Ultima modifica {dataOra(m.modificatoIl)}{m.modificatoDa && <> di {m.modificatoDa}</>}.</>}
            </p>
          </div>

          <Card>
            <CardHeader><CardTitle>Testo</CardTitle></CardHeader>
            <CardContent className="space-y-1.5">
              <EditorEmail ref={editor} value={corpo} onChange={setCorpo} campi={campi} />
              {obbligatori.length > 0 && <p className="text-sm text-muted-foreground">Campi obbligatori: {obbligatori.join(', ')}.</p>}
            </CardContent>
          </Card>

          <Card>
            <CardHeader><CardTitle>Campi disponibili</CardTitle></CardHeader>
            <CardContent className="space-y-2">
              <Table>
                <TableHeader>
                  <TableRow><TableHead>Campo</TableHead><TableHead>Esempio</TableHead><TableHead className="text-center">Nel testo</TableHead><TableHead /></TableRow>
                </TableHeader>
                <TableBody>
                  {campi.map(c => (
                    <TableRow key={c.chiave}>
                      <TableCell>
                        <span draggable title="Trascina nel testo" onDragStart={e => trascina(e, c)} className="cursor-grab active:cursor-grabbing">
                          <Badge variant="outline">⠿ {c.etichetta}</Badge>
                        </span>
                        {c.obbligatorio && <Badge variant="destructive" className="ml-1.5">obbligatorio</Badge>}
                      </TableCell>
                      <TableCell className="whitespace-normal text-muted-foreground">{c.tipo === 'Blocco' ? '(costruito dal sistema)' : c.esempio}</TableCell>
                      <TableCell className="text-center">{corpo.includes(`{{${c.chiave}}}`) && <span aria-label="Usato">✓</span>}</TableCell>
                      <TableCell className="text-right"><Button size="sm" variant="link" onClick={() => editor.current?.inserisci(c.chiave)}>Inserisci</Button></TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
              <p className="text-sm text-muted-foreground">
                Trascina un campo nel testo, oppure usa "Inserisci" per aggiungerlo dove si trova il cursore. "Firma del cliente" e "Pagamento con carta"
                sono segni invisibili: dicono a DocuSign dove mettere la firma e il pagamento, vanno lasciati vicino alle righe "Il Cliente ____".
              </p>
            </CardContent>
          </Card>

          {mancanti.length > 0 && (
            <Alert variant="destructive">
              <AlertDescription>Mancano campi obbligatori: {mancanti.join(', ')}. Rimettili nel testo (trascinali dalla tabella) per poter salvare.</AlertDescription>
            </Alert>
          )}
          {salva.error && <Alert variant="destructive"><AlertDescription>{messaggio(salva.error, 'Salvataggio non riuscito.')}</AlertDescription></Alert>}
          <div className="sticky bottom-0 flex items-center gap-2 border-t bg-background py-3">
            <Button variant="outline" disabled={anteprima} onClick={mostraAnteprima}>{anteprima && <LoaderCircle className="animate-spin" />}Anteprima PDF</Button>
            <Button variant="outline" className="text-amber-700 dark:text-amber-300" disabled={!m.modificato} onClick={ripristina}>Ripristina originale</Button>
            <span className="flex-1" />
            {modificato && <span className="text-sm text-muted-foreground">Modifiche non salvate</span>}
            <Button disabled={!modificato || mancanti.length > 0 || salva.isPending} onClick={() => salva.mutate()}>{salva.isPending && <LoaderCircle className="animate-spin" />}Salva</Button>
          </div>
        </>
      )}
    </div>
  )
}
