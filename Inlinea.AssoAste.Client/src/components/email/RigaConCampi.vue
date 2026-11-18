<script setup lang="ts">
// Campo su una riga (oggetto, mittente, destinatari) con etichette per i segnaposto; il valore è testo semplice con {{X}}.
import { computed, onBeforeUnmount, watch } from 'vue'
import { EditorContent, Extension, useEditor } from '@tiptap/vue-3'
import Document from '@tiptap/extension-document'
import Paragraph from '@tiptap/extension-paragraph'
import Text from '@tiptap/extension-text'
import { UndoRedo } from '@tiptap/extensions'
import { Plus } from '@element-plus/icons-vue'
import { CampoEtichetta } from './CampoEtichetta'
import { daModello, type CampoEmail } from '../../modelliEmail'

const props = defineProps<{ modelValue: string | null; campi: CampoEmail[]; placeholder?: string }>()
const emit = defineEmits<{ 'update:modelValue': [string] }>()

const esc = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
const contenuto = (v: string | null) => `<p>${daModello(esc(v ?? ''))}</p>`

const UnaRiga = Extension.create({
  name: 'unaRiga',
  addKeyboardShortcuts: () => ({ Enter: () => true, 'Shift-Enter': () => true }),
})

const etichette = computed(() => Object.fromEntries(props.campi.map(c => [c.chiave, c.etichetta])))
let ultimo = props.modelValue ?? ''

const editor = useEditor({
  content: contenuto(props.modelValue),
  extensions: [Document.extend({ content: 'paragraph' }), Paragraph, Text, UndoRedo, UnaRiga, CampoEtichetta.configure({ etichette: etichette.value })],
  onUpdate: ({ editor: e }) => {
    ultimo = e.getText({ blockSeparator: '' }).replace(/\n/g, ' ')
    emit('update:modelValue', ultimo)
  },
})

watch(() => props.modelValue, v => {
  if ((v ?? '') !== ultimo && editor.value) {
    ultimo = v ?? ''
    editor.value.commands.setContent(contenuto(v), { emitUpdate: false })
  }
})

onBeforeUnmount(() => editor.value?.destroy())

function inserisci(chiave: string) {
  editor.value?.chain().focus().insertContent({ type: 'campo', attrs: { chiave } }).run()
}
</script>

<template>
  <div class="riga-campi">
    <EditorContent :editor="editor" class="contenuto" :data-placeholder="placeholder" />
    <el-dropdown v-if="campi.length" trigger="click" max-height="300px" @command="inserisci">
      <el-button size="small" text :icon="Plus" aria-label="Inserisci campo">Campo</el-button>
      <template #dropdown>
        <el-dropdown-menu>
          <el-dropdown-item v-for="c in campi" :key="c.chiave" :command="c.chiave">{{ c.etichetta }}</el-dropdown-item>
        </el-dropdown-menu>
      </template>
    </el-dropdown>
  </div>
</template>

<style scoped>
.riga-campi {
  display: flex; align-items: center; gap: 4px; width: 100%;
  border: 1px solid var(--el-border-color); border-radius: 4px; padding: 0 4px 0 10px; background: var(--el-bg-color);
}
.riga-campi:focus-within { border-color: var(--el-color-primary); }
.contenuto { flex: 1; min-width: 0; }
.contenuto :deep(.tiptap) { outline: none; min-height: 30px; line-height: 30px; white-space: nowrap; overflow-x: auto; }
.contenuto :deep(.tiptap p) { margin: 0; }
</style>
