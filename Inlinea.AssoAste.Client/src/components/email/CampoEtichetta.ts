import { Node, VueNodeViewRenderer, mergeAttributes } from '@tiptap/vue-3'
import CampoEtichettaVista from './CampoEtichettaVista.vue'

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
  addNodeView() { return VueNodeViewRenderer(CampoEtichettaVista) },
})
