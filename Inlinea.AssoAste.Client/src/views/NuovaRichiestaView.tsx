import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getRouteApi, Link, useCanGoBack, useNavigate, useRouter } from '@tanstack/react-router'
import { useForm } from '@tanstack/react-form'
import { ArrowLeft, LoaderCircle } from 'lucide-react'
import { toast } from 'sonner'
import { api, etichetta, type SchedaCliente } from '@/api'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import {
  Combobox, ComboboxChip, ComboboxChips, ComboboxChipsInput, ComboboxContent, ComboboxEmpty, ComboboxItem, ComboboxList, ComboboxValue, useComboboxAnchor,
} from '@/components/ui/combobox'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { euro } from '@/lib/formato'

const valoriIniziali = {
  email: '', nome: '', cognome: '', cellulare: '',
  ragioneSociale: '', codiceFiscale: '', partitaIva: '', codiceSdi: '', pec: '', indirizzo: '', comune: '', cap: '', provincia: '',
  numeroProcedura: '', annoProcedura: '', lotto: '', idAsta: '', descrizione: '',
  prodotti: [] as string[], preferenzaPagamento: null as string | null,
}
type Valori = typeof valoriIniziali
type CampoTesto = Exclude<keyof Valori, 'prodotti' | 'preferenzaPagamento' | 'descrizione'>

const campiCliente: [CampoTesto, string][] = [['email', 'E-mail *'], ['cognome', 'Cognome'], ['nome', 'Nome'], ['cellulare', 'Cellulare']]
const campiFatturazione: [CampoTesto, string][] = [
  ['ragioneSociale', 'Ragione sociale'], ['codiceFiscale', 'Codice fiscale'], ['partitaIva', 'Partita IVA'], ['codiceSdi', 'Codice SDI'],
  ['pec', 'PEC'], ['indirizzo', 'Indirizzo'], ['comune', 'Comune'], ['cap', 'CAP'], ['provincia', 'Provincia'],
]
const campiProcedura: [CampoTesto, string][] = [['numeroProcedura', 'Numero procedura'], ['annoProcedura', 'Anno procedura'], ['lotto', 'Lotto'], ['idAsta', 'ID asta']]
// Valori dell'enum MetodoPagamento del Backend (serializzato come stringa).
const pagamenti = ['Bonifico', 'Carta', 'CartaLink'].map(v => ({ value: v as string | null, label: etichetta(v) }))

const vuotoANull = (s: string) => s.trim() || null

/** Prodotto scelgibile (GET /incidenti/prodotti: attivi, senza Bollo). */
type Prodotto = { id: string; nome: string; prezzo: number }

// Campi che il Backend restituisce per un cliente già presente (stessi nomi del form).
const campiPrecompilati = ['nome', 'cognome', 'cellulare', 'ragioneSociale', 'codiceFiscale', 'partitaIva', 'codiceSdi', 'pec', 'indirizzo', 'comune', 'cap', 'provincia'] as const
type ContattoTrovato = { id: string } & Record<(typeof campiPrecompilati)[number], string | null>

/** Corpo per POST /incidenti (stesso AcquistoRequest del sito): la fatturazione prende nome e cognome del cliente. */
function corpoRichiesta(v: Valori) {
  const [nome, cognome] = [vuotoANull(v.nome), vuotoANull(v.cognome)]
  return {
    email: v.email.trim(), nome, cognome, cellulare: vuotoANull(v.cellulare),
    fatturazione: {
      nome, cognome, ragioneSociale: vuotoANull(v.ragioneSociale), codiceFiscale: vuotoANull(v.codiceFiscale), partitaIva: vuotoANull(v.partitaIva),
      codiceSdi: vuotoANull(v.codiceSdi), pec: vuotoANull(v.pec), indirizzo: vuotoANull(v.indirizzo), comune: vuotoANull(v.comune),
      cap: vuotoANull(v.cap), provincia: vuotoANull(v.provincia),
    },
    preferenzaPagamento: v.preferenzaPagamento,
    numeroProcedura: vuotoANull(v.numeroProcedura), annoProcedura: vuotoANull(v.annoProcedura), lotto: vuotoANull(v.lotto),
    idAsta: vuotoANull(v.idAsta), descrizione: vuotoANull(v.descrizione), prodotti: v.prodotti,
  }
}

const route = getRouteApi('/richieste/nuova')

export function NuovaRichiestaView() {
  const { cliente } = route.useSearch()
  // stessa chiave della scheda cliente: arrivando da lì è già in cache
  const scheda = useQuery({ queryKey: ['cliente', cliente], queryFn: () => api<SchedaCliente>(`/api/clienti/${cliente}`), enabled: !!cliente })
  if (!cliente) return <FormNuovaRichiesta />
  if (scheda.isPending) return <LoaderCircle className="mx-auto mt-16 size-6 animate-spin text-muted-foreground" aria-label="Caricamento" />
  if (scheda.isError) return <Alert variant="destructive"><AlertDescription>{scheda.error.message}</AlertDescription></Alert>
  return <FormNuovaRichiesta key={cliente} contatto={scheda.data.contatto} />
}

/** contatto: cliente scelto dalla sua scheda; il form parte compilato con i suoi dati e la richiesta si collega a lui (email non modificabile). */
function FormNuovaRichiesta({ contatto }: { contatto?: ContattoTrovato & { email: string | null } }) {
  const router = useRouter()
  const canGoBack = useCanGoBack()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const prodotti = useQuery({ queryKey: ['incidenti', 'prodotti'], queryFn: () => api<Prodotto[]>('/incidenti/prodotti') })
  const ancora = useComboboxAnchor()

  const salva = useMutation({
    mutationFn: (v: Valori) => api<{ incidentId: string; ticket: string }>(contatto ? `/incidenti?contattoId=${contatto.id}` : '/incidenti',
      { method: 'POST', body: JSON.stringify(corpoRichiesta(v)) }),
    onSuccess: r => {
      void queryClient.invalidateQueries({ queryKey: ['richieste'] })
      toast.success(`Richiesta ${r.ticket} inserita`)
      // replace: con "indietro" dal dettaglio non si torna al form già salvato
      void navigate({ to: '/richieste/$id', params: { id: r.incidentId }, replace: true })
    },
  })
  const iniziali = contatto
    ? { ...valoriIniziali, email: contatto.email ?? '', ...Object.fromEntries(campiPrecompilati.map(k => [k, contatto[k] ?? ''])) }
    : valoriIniziali
  const form = useForm({ defaultValues: iniziali, onSubmit: ({ value }) => salva.mutateAsync(value).catch(() => {}) })

  // Cliente già presente: riempie solo i campi ancora vuoti, non sovrascrive quanto scritto dallo staff.
  const [cercata, setCercata] = useState(contatto?.email ?? '')
  const [trovato, setTrovato] = useState<ContattoTrovato | null>(contatto ?? null)
  async function precompila(valore: string) {
    const email = valore.trim()
    if (contatto || !email.includes('@') || email === cercata) return
    setCercata(email)
    // è solo una comodità: se la ricerca fallisce si compila a mano
    const c = await api<ContattoTrovato | undefined>(`/incidenti/contatto?email=${encodeURIComponent(email)}`).catch(() => undefined)
    setTrovato(c ?? null)
    if (c) for (const k of campiPrecompilati) if (!form.getFieldValue(k).trim() && c[k]) form.setFieldValue(k, c[k])
  }

  const testo = ([k, etichettaCampo]: [CampoTesto, string]) => (
    <form.Field key={k} name={k} validators={k === 'email' ? { onSubmit: ({ value }) => (value.trim() ? undefined : "L'e-mail è obbligatoria.") } : undefined}>
      {f => (
        <div className="space-y-1.5">
          <Label htmlFor={`nuova-${k}`}>{etichettaCampo}</Label>
          <Input id={`nuova-${k}`} type={k === 'email' || k === 'pec' ? 'email' : 'text'} value={f.state.value} onBlur={() => { f.handleBlur(); if (k === 'email') void precompila(f.state.value) }}
            onChange={e => f.handleChange(e.target.value)} aria-invalid={f.state.meta.errors.length > 0} readOnly={k === 'email' && !!contatto} />
          {f.state.meta.errors.map(e => <p key={String(e)} className="text-sm text-destructive">{String(e)}</p>)}
        </div>
      )}
    </form.Field>
  )
  const griglia = 'grid grid-cols-[repeat(auto-fill,minmax(14rem,1fr))] gap-x-4 gap-y-3'

  return (
    <div className="max-w-350 space-y-4">
      <Button variant="ghost" onClick={() => (canGoBack ? router.history.back() : router.navigate({ to: '/' }))}><ArrowLeft />Indietro</Button>
      <h1 className="text-2xl font-semibold">Nuova richiesta</h1>

      <form className="space-y-4" onSubmit={e => { e.preventDefault(); void form.handleSubmit() }}>
        {salva.isError && <Alert variant="destructive"><AlertDescription>{salva.error.message}</AlertDescription></Alert>}

        <Card>
          <CardHeader><CardTitle>Cliente</CardTitle></CardHeader>
          <CardContent className="space-y-2">
            <div className={griglia}>{campiCliente.map(testo)}</div>
            {trovato
              ? (
                <p className="text-sm">
                  {contatto ? 'Richiesta per il cliente' : 'Cliente già presente:'}{' '}
                  <Link to="/clienti/$id" params={{ id: trovato.id }} target="_blank" className="font-medium underline">
                    {[trovato.cognome, trovato.nome, trovato.ragioneSociale].filter(Boolean).join(' ') || cercata}
                  </Link>
                  {contatto ? '. I campi sono compilati con i dati della sua scheda.' : '. I campi vuoti sono stati compilati con i suoi dati; la richiesta sarà collegata a lui.'}
                </p>
              )
              : <p className="text-sm text-muted-foreground">Se l'e-mail è già di un cliente, i campi vuoti si compilano con i suoi dati e la richiesta viene collegata a lui.</p>}
          </CardContent>
        </Card>

        <Card>
          <CardHeader><CardTitle>Fatturazione</CardTitle></CardHeader>
          <CardContent><div className={griglia}>{campiFatturazione.map(testo)}</div></CardContent>
        </Card>

        <Card>
          <CardHeader><CardTitle>Richiesta</CardTitle></CardHeader>
          <CardContent className="space-y-4">
            <form.Field name="prodotti" validators={{ onSubmit: ({ value }) => (value.length ? undefined : 'Scegli almeno un prodotto.') }}>
              {f => (
                <div className="space-y-1.5">
                  <Label htmlFor="nuova-prodotti">Prodotti *</Label>
                  {prodotti.isError && <Alert variant="destructive"><AlertDescription>{prodotti.error.message}</AlertDescription></Alert>}
                  {/* si cerca scrivendo: con molti prodotti una lista di caselle non si legge */}
                  <Combobox
                    multiple items={prodotti.data ?? []} value={(prodotti.data ?? []).filter(p => f.state.value.includes(p.id))}
                    onValueChange={scelti => f.handleChange(scelti.map(p => p.id))}
                    itemToStringLabel={p => p.nome} isItemEqualToValue={(a, b) => a.id === b.id}
                  >
                    <ComboboxChips ref={ancora} aria-invalid={f.state.meta.errors.length > 0}>
                      <ComboboxValue>
                        {(scelti: Prodotto[]) => scelti.map(p => <ComboboxChip key={p.id}>{p.nome}</ComboboxChip>)}
                      </ComboboxValue>
                      <ComboboxChipsInput id="nuova-prodotti" placeholder={prodotti.isPending ? 'Caricamento…' : 'Cerca un prodotto'} />
                    </ComboboxChips>
                    <ComboboxContent anchor={ancora}>
                      <ComboboxEmpty>Nessun prodotto trovato.</ComboboxEmpty>
                      <ComboboxList>
                        {(p: Prodotto) => (
                          <ComboboxItem key={p.id} value={p}>
                            {p.nome}<span className="ml-auto text-muted-foreground tabular-nums">{euro(p.prezzo)}</span>
                          </ComboboxItem>
                        )}
                      </ComboboxList>
                    </ComboboxContent>
                  </Combobox>
                  <p className="text-sm text-muted-foreground">Il Bollo Digitale, se serve, lo aggiunge il sistema.</p>
                  {f.state.meta.errors.map(e => <p key={String(e)} className="text-sm text-destructive">{String(e)}</p>)}
                </div>
              )}
            </form.Field>

            <form.Field name="preferenzaPagamento" validators={{ onSubmit: ({ value }) => (value ? undefined : 'Scegli il metodo di pagamento.') }}>
              {f => (
                <div className="max-w-80 space-y-1.5">
                  <Label>Pagamento *</Label>
                  <Select items={pagamenti} value={f.state.value} onValueChange={v => f.handleChange(v ?? null)}>
                    <SelectTrigger className="w-full" aria-label="Pagamento"><SelectValue placeholder="Scegli…" /></SelectTrigger>
                    <SelectContent>{pagamenti.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
                  </Select>
                  {f.state.meta.errors.map(e => <p key={String(e)} className="text-sm text-destructive">{String(e)}</p>)}
                </div>
              )}
            </form.Field>

            <div className={griglia}>{campiProcedura.map(testo)}</div>

            <form.Field name="descrizione">
              {f => (
                <div className="space-y-1.5">
                  <Label htmlFor="nuova-descrizione">Descrizione</Label>
                  <Textarea id="nuova-descrizione" rows={4} value={f.state.value} onChange={e => f.handleChange(e.target.value)} />
                </div>
              )}
            </form.Field>
          </CardContent>
        </Card>

        <p className="text-sm text-muted-foreground">Al salvataggio il cliente riceve l'e-mail di conferma con le istruzioni per firma e pagamento, come dal sito.</p>
        <div className="flex justify-end gap-2">
          <Button type="submit" disabled={salva.isPending}>{salva.isPending && <LoaderCircle className="animate-spin" />}Inserisci richiesta</Button>
        </div>
      </form>
    </div>
  )
}
