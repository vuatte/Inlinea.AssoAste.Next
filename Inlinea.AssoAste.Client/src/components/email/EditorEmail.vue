<script setup lang="ts">
// Editor visuale del corpo: formattazione di base, link (anche verso un campo) ed etichette per i segnaposto.
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { EditorContent, useEditor } from '@tiptap/vue-3'
import StarterKit from '@tiptap/starter-kit'
import Link from '@tiptap/extension-link'
import { ArrowDown } from '@element-plus/icons-vue'
import { CampoEtichetta } from './CampoEtichetta'
import { aModello, daModello, type CampoEmail } from '../../modelliEmail'

const props = defineProps<{ modelValue: string; campi: CampoEmail[] }>()
const emit = defineEmits<{ 'update:modelValue': [string] }>()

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

const etichette = computed(() => Object.fromEntries(props.campi.map(c => [c.chiave, c.etichetta])))
let ultimo = props.modelValue

const editor = useEditor({
  content: daModello(props.modelValue),
  extensions: [
    StarterKit.configure({ link: false, heading: { levels: [2, 3] }, code: false, codeBlock: false, blockquote: false, strike: false }),
    LinkConStile,
    CampoEtichetta.configure({ etichette: etichette.value }),
  ],
  onUpdate: ({ editor: e }) => {
    ultimo = aModello(e.getHTML())
    emit('update:modelValue', ultimo)
  },
})

// Valore cambiato dall'esterno (caricamento, ripristino originale): ricarica il contenuto.
watch(() => props.modelValue, v => {
  if (v !== ultimo && editor.value) {
    ultimo = v
    editor.value.commands.setContent(daModello(v), { emitUpdate: false })
  }
})

onBeforeUnmount(() => editor.value?.destroy())

const inseribili = computed(() => props.campi.filter(c => c.tipo !== 'Link'))
const campiLink = computed(() => props.campi.filter(c => c.tipo === 'Link'))

function inserisci(chiave: string) {
  editor.value?.chain().focus().insertContent({ type: 'campo', attrs: { chiave } }).run()
}

/** Link verso un campo di tipo Link nel punto del cursore (usato dall'elenco dei campi della pagina). */
function inserisciLink(chiave: string, testo: string) {
  editor.value?.chain().focus().insertContent({ type: 'text', text: testo, marks: [{ type: 'link', attrs: { href: `{{${chiave}}}` } }] }).run()
}

defineExpose({ inserisci, inserisciLink })

// Dialog link: indirizzo web oppure un campo di tipo Link.
const dlgLink = ref(false)
const tipoLink = ref<'web' | 'campo'>('web')
const urlWeb = ref('')
const campoLink = ref('')
const testoLink = ref('')

function apriLink() {
  const href = (editor.value?.getAttributes('link').href as string | undefined) ?? ''
  const m = href.match(/^\{\{([A-Za-z0-9_.]+)\}\}$/)
  tipoLink.value = m || (!href && campiLink.value.length) ? 'campo' : 'web'
  campoLink.value = m?.[1] ?? campiLink.value[0]?.chiave ?? ''
  urlWeb.value = m ? '' : href
  testoLink.value = ''
  dlgLink.value = true
}

const selezioneVuota = computed(() => editor.value?.state.selection.empty ?? true)

function applicaLink() {
  const href = tipoLink.value === 'campo' ? `{{${campoLink.value}}}` : urlWeb.value.trim()
  const e = editor.value
  if (!e || !href) return
  if (e.isActive('link') || !e.state.selection.empty) e.chain().focus().extendMarkRange('link').setLink({ href }).run()
  else e.chain().focus().insertContent({ type: 'text', text: testoLink.value.trim() || 'link', marks: [{ type: 'link', attrs: { href } }] }).run()
  dlgLink.value = false
}

function togliLink() {
  editor.value?.chain().focus().extendMarkRange('link').unsetLink().run()
  dlgLink.value = false
}
</script>

<template>
  <div class="editor-email">
    <div v-if="editor" class="barra" role="toolbar" aria-label="Formattazione">
      <el-button-group>
        <el-button size="small" :type="editor.isActive('bold') ? 'primary' : 'default'" aria-label="Grassetto" @click="editor.chain().focus().toggleBold().run()"><b>G</b></el-button>
        <el-button size="small" :type="editor.isActive('italic') ? 'primary' : 'default'" aria-label="Corsivo" @click="editor.chain().focus().toggleItalic().run()"><i>C</i></el-button>
        <el-button size="small" :type="editor.isActive('underline') ? 'primary' : 'default'" aria-label="Sottolineato" @click="editor.chain().focus().toggleUnderline().run()"><u>S</u></el-button>
      </el-button-group>
      <el-button-group>
        <el-button size="small" :type="editor.isActive('bulletList') ? 'primary' : 'default'" @click="editor.chain().focus().toggleBulletList().run()">• Elenco</el-button>
        <el-button size="small" :type="editor.isActive('orderedList') ? 'primary' : 'default'" @click="editor.chain().focus().toggleOrderedList().run()">1. Elenco</el-button>
      </el-button-group>
      <el-button size="small" :type="editor.isActive('link') ? 'primary' : 'default'" @click="apriLink">Link</el-button>
      <el-button-group>
        <el-button size="small" aria-label="Annulla" :disabled="!editor.can().undo()" @click="editor.chain().focus().undo().run()">↶</el-button>
        <el-button size="small" aria-label="Ripeti" :disabled="!editor.can().redo()" @click="editor.chain().focus().redo().run()">↷</el-button>
      </el-button-group>
      <el-dropdown trigger="click" max-height="320px" @command="inserisci">
        <el-button size="small" type="success" plain>+ Inserisci campo<el-icon class="el-icon--right"><ArrowDown /></el-icon></el-button>
        <template #dropdown>
          <el-dropdown-menu>
            <el-dropdown-item v-for="c in inseribili" :key="c.chiave" :command="c.chiave">
              {{ c.etichetta }}<span v-if="c.tipo === 'Blocco'" class="nota">&nbsp;(blocco)</span>
            </el-dropdown-item>
          </el-dropdown-menu>
        </template>
      </el-dropdown>
    </div>
    <EditorContent :editor="editor" class="contenuto" />

    <el-dialog v-model="dlgLink" title="Link" width="460px" append-to-body>
      <el-radio-group v-model="tipoLink" class="riga">
        <el-radio-button value="campo" :disabled="!campiLink.length">A un campo</el-radio-button>
        <el-radio-button value="web">A un indirizzo web</el-radio-button>
      </el-radio-group>
      <el-select v-if="tipoLink === 'campo'" v-model="campoLink" class="riga" placeholder="Scegli il campo">
        <el-option v-for="c in campiLink" :key="c.chiave" :value="c.chiave" :label="c.etichetta" />
      </el-select>
      <el-input v-else v-model="urlWeb" class="riga" placeholder="https://..." />
      <el-input v-if="selezioneVuota && !editor?.isActive('link')" v-model="testoLink" class="riga" placeholder="Testo del link (es. clicca qui)" />
      <template #footer>
        <el-button v-if="editor?.isActive('link')" type="danger" plain @click="togliLink">Togli link</el-button>
        <el-button @click="dlgLink = false">Annulla</el-button>
        <el-button type="primary" @click="applicaLink">Applica</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.editor-email { border: 1px solid var(--el-border-color); border-radius: 4px; background: var(--el-bg-color); }
.barra { display: flex; flex-wrap: wrap; gap: 6px; padding: 6px; border-bottom: 1px solid var(--el-border-color-lighter); }
.contenuto :deep(.tiptap) { min-height: 280px; padding: 10px 14px; outline: none; line-height: 1.5; }
.contenuto :deep(.tiptap p) { margin: 0 0 10px; }
.contenuto :deep(.tiptap a) { color: var(--el-color-primary); text-decoration: underline; }
.nota { color: var(--el-text-color-secondary); font-size: 12px; }
.riga { width: 100%; margin-bottom: 10px; }
</style>
