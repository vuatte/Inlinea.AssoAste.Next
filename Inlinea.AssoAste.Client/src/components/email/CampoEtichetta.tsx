import { Node, NodeViewWrapper, ReactNodeViewRenderer, mergeAttributes, type ReactNodeViewProps } from '@tiptap/react'
import { X } from 'lucide-react'
import { cn } from '@/lib/utils'

export interface OpzioniCampo { etichette: Record<string, string> }

/** Segnaposto come etichetta indivisibile: salvato come `{{Chiave}}` (renderText / aModello). */
export const CampoEtichetta = Node.create<OpzioniCampo>({
  name: 'campo',
  group: 'inline',
  inline: true,
  atom: true,
  selectable: true,
  draggable: true,
  addOptions: () => ({ etichette: {} }),
  addAttributes: () => ({
    chiave: { default: null, parseHTML: el => el.getAttribute('data-campo'), renderHTML: () => ({}) },
  }),
  parseHTML: () => [{ tag: 'span[data-campo]' }],
  renderHTML({ node, HTMLAttributes }) {
    return ['span', mergeAttributes(HTMLAttributes, { 'data-campo': node.attrs.chiave }), `{{${node.attrs.chiave}}}`]
  },
  renderText: ({ node }) => `{{${node.attrs.chiave}}}`,
  addNodeView() { return ReactNodeViewRenderer(VistaCampo) },
})

// eslint-disable-next-line react/only-export-components -- nodo Tiptap e sua vista React restano insieme; costa solo il fast refresh di questo file
function VistaCampo({ node, extension, editor, selected, deleteNode }: ReactNodeViewProps) {
  const chiave = node.attrs.chiave as string
  const etichetta = (extension.options as OpzioniCampo).etichette[chiave]
  return (
    <NodeViewWrapper
      as="span" data-drag-handle
      title={etichetta ? 'Trascina per spostare, × per eliminare' : 'Campo non valido per questo modello: eliminalo'}
      className={cn(
        'mx-px inline-flex cursor-grab items-center gap-0.5 rounded-md border px-1.5 align-baseline text-xs leading-5 select-none',
        etichetta ? 'border-primary/30 bg-primary/10 text-primary' : 'border-destructive/40 bg-destructive/10 text-destructive',
        selected && 'ring-2 ring-ring',
      )}
    >
      {etichetta ?? chiave}
      {editor.isEditable && (
        <button type="button" aria-label={`Elimina ${etichetta ?? chiave}`} className="rounded-sm opacity-60 hover:opacity-100" onClick={deleteNode}>
          <X className="size-3" />
        </button>
      )}
    </NodeViewWrapper>
  )
}
