import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'
import { LoaderCircle } from 'lucide-react'
import { api } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group'
import { dataOra } from '@/lib/formato'

type Canale = 'DocuSign' | 'AssoAste'
interface Impostazioni { canaleEmailFirma: Canale; modificatoIl: string | null; modificatoDa: string | null }

const CANALI: { valore: Canale; descrizione: string }[] = [
  { valore: 'DocuSign', descrizione: 'L\'email la spedisce DocuSign: oggetto e testo dal modello «Email della busta DocuSign», grafica e mittente DocuSign; il cliente firma con un clic.' },
  { valore: 'AssoAste', descrizione: 'L\'email la spedisce AssoAste con il modello «Invito alla firma del contratto (da AssoAste)», personalizzabile; il cliente firma dal pulsante nell\'email (o da «Servizi acquistati» dopo l\'accesso al sito).' },
]

export function ImpostazioniView() {
  const queryClient = useQueryClient()
  const imp = useQuery({ queryKey: ['impostazioni'], queryFn: () => api<Impostazioni>('/api/impostazioni') })
  const [scelta, setScelta] = useState<Canale | null>(null)
  const corrente = scelta ?? imp.data?.canaleEmailFirma

  const salva = useMutation({
    mutationFn: (canaleEmailFirma: Canale) => api('/api/impostazioni', { method: 'PUT', body: JSON.stringify({ canaleEmailFirma }) }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['impostazioni'] })
      setScelta(null)
      toast.success('Impostazioni salvate.')
    },
    onError: e => toast.error(e.message),
  })

  return (
    <div className="max-w-2xl space-y-4">
      <h1 className="text-2xl font-semibold">Impostazioni</h1>
      {imp.isError && <Alert variant="destructive"><AlertDescription>{imp.error.message}</AlertDescription></Alert>}
      {imp.isPending && <LoaderCircle className="mx-auto mt-10 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />}
      {imp.data && corrente && (
        <Card>
          <CardHeader>
            <CardTitle>Email di firma del contratto</CardTitle>
            <CardDescription>
              Chi spedisce al cliente l'email con cui firmare il contratto.
              {imp.data.modificatoIl && <> Ultima modifica {dataOra(imp.data.modificatoIl)}{imp.data.modificatoDa && <> di {imp.data.modificatoDa}</>}.</>}
            </CardDescription>
          </CardHeader>
          <CardContent>
            <RadioGroup value={corrente} onValueChange={v => setScelta(v as Canale)}>
              {CANALI.map(c => (
                <label key={c.valore} className="flex cursor-pointer items-start gap-3 rounded-lg border p-3">
                  <RadioGroupItem value={c.valore} className="mt-0.5" />
                  <span className="space-y-0.5">
                    <span className="block text-sm font-medium">{c.valore}</span>
                    <span className="block text-sm text-muted-foreground">{c.descrizione}</span>
                  </span>
                </label>
              ))}
            </RadioGroup>
          </CardContent>
          <CardFooter className="justify-end">
            <Button disabled={corrente === imp.data.canaleEmailFirma || salva.isPending} onClick={() => salva.mutate(corrente)}>
              {salva.isPending && <LoaderCircle className="animate-spin" />}Salva
            </Button>
          </CardFooter>
        </Card>
      )}
    </div>
  )
}
