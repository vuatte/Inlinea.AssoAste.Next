// Editor visuale del corpo: formattazione di base, link (anche verso un campo) ed etichette per i segnaposto.
import { useEffect, useImperativeHandle, useRef, useState, type ReactNode, type Ref } from 'react'
import { EditorContent, useEditor, useEditorState } from '@tiptap/react'
import StarterKit from '@tiptap/starter-kit'
import Link from '@tiptap/extension-link'
import { ChevronDown, Redo2, Undo2 } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { aModello, daModello, type CampoEmail } from '@/lib/modelliEmail'
import { CampoEtichetta } from './CampoEtichetta'

const SEGNAPOSTO = /^\{\{[A-Za-z0-9_.]+\}\}$/

// Link con attributo style: i pulsanti dei testi originali (colore, padding) restano pulsanti dopo una modifica.
const LinkConStile = Link.extend({
  addAttributes() {
    return { ...this.parent?.(), style: { default: null } }
  },
}).configure({
  openOnClick: false,
  HTMLAttributes: { rel: null, target: null },
  isAllowedUri: (url, ctx) => SEGNAPOSTO.test(url ?? '') || ctx.defaultValidate(url ?? ''),
})

export interface EditorEmailApi {
  /** Etichetta del campo nel punto del cursore. */
  inserisci: (chiave: string) => void
  /** Link verso un campo di tipo Link nel punto del cursore. */
  inserisciLink: (chiave: string, testo: string) => void
}

/** `conValori`: testo di una sola richiesta, le etichette mostrano il valore reale (arriva in `esempio`). */
export function EditorEmail({ value, onChange, campi, conValori, ref }: {
  value: string; onChange: (v: string) => void; campi: CampoEmail[]; conValori?: boolean; ref?: Ref<EditorEmailApi>
}) {
  const ultimo = useRef(value)
  const notifica = useRef(onChange)
  useEffect(() => { notifica.current = onChange })

  // le opzioni dell'editor sono lette solo alla creazione: i campi arrivano col modello, già caricato al mount
  const editor = useEditor({
    content: daModello(value),
    extensions: [
      StarterKit.configure({ link: false, heading: { levels: [2, 3] }, code: false, codeBlock: false, blockquote: false, strike: false }),
      LinkConStile,
      CampoEtichetta.configure({
        etichette: Object.fromEntries(campi.map(c => [c.chiave, c.etichetta])),
        valori: conValori ? Object.fromEntries(campi.map(c => [c.chiave, c.esempio])) : {},
      }),
    ],
    editorProps: {
      attributes: {
        role: 'textbox', 'aria-multiline': 'true', 'aria-label': 'Testo dell\'email',
        class: 'min-h-72 px-3.5 py-2.5 leading-normal outline-none [&_p]:mb-2.5 [&_a]:text-primary [&_a]:underline [&_ul]:list-disc [&_ul]:pl-6 [&_ol]:list-decimal [&_ol]:pl-6 [&_h2]:text-lg [&_h2]:font-semibold [&_h3]:font-semibold',
      },
    },
    onUpdate: ({ editor: e }) => {
      ultimo.current = aModello(e.getHTML())
      notifica.current(ultimo.current)
    },
  })

  // Valore cambiato dall'esterno (caricamento, ripristino originale): ricarica il contenuto.
  useEffect(() => {
    if (value !== ultimo.current && editor) {
      ultimo.current = value
      editor.commands.setContent(daModello(value), { emitUpdate: false })
    }
  }, [value, editor])

  // la barra si aggiorna a ogni transazione (l'editor React non ri-renderizza da solo)
  const stato = useEditorState({
    editor,
    selector: ({ editor: e }) => e && {
      bold: e.isActive('bold'), italic: e.isActive('italic'), underline: e.isActive('underline'),
      bulletList: e.isActive('bulletList'), orderedList: e.isActive('orderedList'), link: e.isActive('link'),
      undo: e.can().undo(), redo: e.can().redo(), vuota: e.state.selection.empty,
    },
  })

  const inserisci = (chiave: string) => editor?.chain().focus().insertContent({ type: 'campo', attrs: { chiave } }).run()
  const inserisciLink = (chiave: string, testo: string) =>
    editor?.chain().focus().insertContent({ type: 'text', text: testo, marks: [{ type: 'link', attrs: { href: `{{${chiave}}}` } }] }).run()
  useImperativeHandle(ref, () => ({ inserisci, inserisciLink }))

  const inseribili = campi.filter(c => c.tipo !== 'Link')
  const campiLink = campi.filter(c => c.tipo === 'Link')

  // Dialog link: indirizzo web oppure un campo di tipo Link.
  const [dlgLink, setDlgLink] = useState(false)
  const [tipoLink, setTipoLink] = useState<'web' | 'campo'>('web')
  const [urlWeb, setUrlWeb] = useState('')
  const [campoLink, setCampoLink] = useState('')
  const [testoLink, setTestoLink] = useState('')

  function apriLink() {
    const href = (editor?.getAttributes('link').href as string | undefined) ?? ''
    const m = href.match(/^\{\{([A-Za-z0-9_.]+)\}\}$/)
    setTipoLink(m || (!href && campiLink.length) ? 'campo' : 'web')
    setCampoLink(m?.[1] ?? campiLink[0]?.chiave ?? '')
    setUrlWeb(m ? '' : href)
    setTestoLink('')
    setDlgLink(true)
  }

  function applicaLink() {
    const href = tipoLink === 'campo' ? `{{${campoLink}}}` : urlWeb.trim()
    if (!editor || !href) return
    if (editor.isActive('link') || !editor.state.selection.empty) editor.chain().focus().extendMarkRange('link').setLink({ href }).run()
    else editor.chain().focus().insertContent({ type: 'text', text: testoLink.trim() || 'link', marks: [{ type: 'link', attrs: { href } }] }).run()
    setDlgLink(false)
  }

  function togliLink() {
    editor?.chain().focus().extendMarkRange('link').unsetLink().run()
    setDlgLink(false)
  }

  const comando = (attivo: boolean | undefined, etichetta: string, azione: () => void, contenuto: ReactNode) => (
    <Button type="button" size="sm" variant={attivo ? 'default' : 'outline'} aria-label={etichetta} aria-pressed={attivo} onClick={azione}>{contenuto}</Button>
  )

  return (
    <div className="w-full rounded-lg border border-input focus-within:border-ring dark:bg-input/30">
      {editor && stato && (
        <div className="flex flex-wrap gap-1.5 border-b p-1.5" role="toolbar" aria-label="Formattazione">
          {comando(stato.bold, 'Grassetto', () => editor.chain().focus().toggleBold().run(), <b>G</b>)}
          {comando(stato.italic, 'Corsivo', () => editor.chain().focus().toggleItalic().run(), <i>C</i>)}
          {comando(stato.underline, 'Sottolineato', () => editor.chain().focus().toggleUnderline().run(), <u>S</u>)}
          {comando(stato.bulletList, 'Elenco puntato', () => editor.chain().focus().toggleBulletList().run(), '• Elenco')}
          {comando(stato.orderedList, 'Elenco numerato', () => editor.chain().focus().toggleOrderedList().run(), '1. Elenco')}
          {comando(stato.link, 'Link', apriLink, 'Link')}
          <Button type="button" size="sm" variant="outline" aria-label="Annulla" disabled={!stato.undo} onClick={() => editor.chain().focus().undo().run()}><Undo2 /></Button>
          <Button type="button" size="sm" variant="outline" aria-label="Ripeti" disabled={!stato.redo} onClick={() => editor.chain().focus().redo().run()}><Redo2 /></Button>
          <DropdownMenu>
            <DropdownMenuTrigger render={<Button type="button" size="sm" variant="secondary" />}>+ Inserisci campo<ChevronDown /></DropdownMenuTrigger>
            <DropdownMenuContent className="max-h-80">
              {inseribili.map(c => (
                <DropdownMenuItem key={c.chiave} onClick={() => inserisci(c.chiave)}>
                  {c.etichetta}{c.tipo === 'Blocco' && <span className="text-xs text-muted-foreground">(blocco)</span>}
                </DropdownMenuItem>
              ))}
            </DropdownMenuContent>
          </DropdownMenu>
        </div>
      )}
      <EditorContent editor={editor} />

      <Dialog open={dlgLink} onOpenChange={setDlgLink}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader><DialogTitle>Link</DialogTitle></DialogHeader>
          <RadioGroup value={tipoLink} onValueChange={v => setTipoLink(v as 'web' | 'campo')} className="flex gap-4" aria-label="Destinazione del link">
            <Label className="font-normal"><RadioGroupItem value="campo" disabled={!campiLink.length} />A un campo</Label>
            <Label className="font-normal"><RadioGroupItem value="web" />A un indirizzo web</Label>
          </RadioGroup>
          {tipoLink === 'campo'
            ? (
              <Select items={campiLink.map(c => ({ value: c.chiave, label: c.etichetta }))} value={campoLink} onValueChange={v => setCampoLink(v ?? '')}>
                <SelectTrigger className="w-full" aria-label="Campo del link"><SelectValue placeholder="Scegli il campo" /></SelectTrigger>
                <SelectContent>{campiLink.map(c => <SelectItem key={c.chiave} value={c.chiave}>{c.etichetta}</SelectItem>)}</SelectContent>
              </Select>
            )
            : <Input value={urlWeb} onChange={e => setUrlWeb(e.target.value)} placeholder="https://..." aria-label="Indirizzo web" />}
          {stato?.vuota && !stato.link && (
            <Input value={testoLink} onChange={e => setTestoLink(e.target.value)} placeholder="Testo del link (es. clicca qui)" aria-label="Testo del link" />
          )}
          <DialogFooter>
            {stato?.link && <Button variant="destructive" onClick={togliLink}>Togli link</Button>}
            <Button variant="outline" onClick={() => setDlgLink(false)}>Annulla</Button>
            <Button onClick={applicaLink}>Applica</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}
