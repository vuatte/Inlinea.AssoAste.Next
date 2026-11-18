// Campo su una riga (oggetto, mittente, destinatari) con etichette per i segnaposto; il valore è testo semplice con {{X}}.
import { useEffect, useRef } from 'react'
import { EditorContent, Extension, useEditor } from '@tiptap/react'
import Document from '@tiptap/extension-document'
import Paragraph from '@tiptap/extension-paragraph'
import Text from '@tiptap/extension-text'
import { UndoRedo } from '@tiptap/extensions'
import { Plus } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { daModello, type CampoEmail } from '@/lib/modelliEmail'
import { CampoEtichetta } from './CampoEtichetta'

const esc = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
const contenuto = (v: string | null) => `<p>${daModello(esc(v ?? ''))}</p>`

const UnaRiga = Extension.create({
  name: 'unaRiga',
  addKeyboardShortcuts: () => ({ Enter: () => true, 'Shift-Enter': () => true }),
})

export function RigaConCampi({ id, value, onChange, campi, etichetta }: {
  id?: string; value: string | null; onChange: (v: string) => void; campi: CampoEmail[]; etichetta: string
}) {
  const ultimo = useRef(value ?? '')
  const notifica = useRef(onChange)
  useEffect(() => { notifica.current = onChange })

  // le opzioni dell'editor sono lette solo alla creazione: i campi arrivano col modello, già caricato al mount
  const editor = useEditor({
    content: contenuto(value),
    extensions: [
      Document.extend({ content: 'paragraph' }), Paragraph, Text, UndoRedo, UnaRiga,
      CampoEtichetta.configure({ etichette: Object.fromEntries(campi.map(c => [c.chiave, c.etichetta])) }),
    ],
    editorProps: {
      attributes: {
        ...(id ? { id } : {}), role: 'textbox', 'aria-label': etichetta,
        class: 'min-h-8 overflow-x-auto leading-8 whitespace-nowrap outline-none [&_p]:m-0',
      },
    },
    onUpdate: ({ editor: e }) => {
      ultimo.current = e.getText({ blockSeparator: '' }).replace(/\n/g, ' ')
      notifica.current(ultimo.current)
    },
  })

  // Valore cambiato dall'esterno (caricamento, ripristino originale): ricarica il contenuto.
  useEffect(() => {
    if ((value ?? '') !== ultimo.current && editor) {
      ultimo.current = value ?? ''
      editor.commands.setContent(contenuto(value), { emitUpdate: false })
    }
  }, [value, editor])

  return (
    <div className="flex w-full items-center gap-1 rounded-lg border border-input bg-transparent pr-1 pl-2.5 text-sm focus-within:border-ring focus-within:ring-3 focus-within:ring-ring/50 dark:bg-input/30">
      <EditorContent editor={editor} className="min-w-0 flex-1" />
      {campi.length > 0 && (
        <DropdownMenu>
          <DropdownMenuTrigger render={<Button variant="ghost" size="sm" aria-label={`Inserisci campo in ${etichetta}`} />}>
            <Plus />Campo
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="max-h-72">
            {campi.map(c => (
              <DropdownMenuItem key={c.chiave} onClick={() => editor?.chain().focus().insertContent({ type: 'campo', attrs: { chiave: c.chiave } }).run()}>
                {c.etichetta}
              </DropdownMenuItem>
            ))}
          </DropdownMenuContent>
        </DropdownMenu>
      )}
    </div>
  )
}
