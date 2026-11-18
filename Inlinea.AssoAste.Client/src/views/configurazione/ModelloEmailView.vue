<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { onBeforeRouteLeave, useRouter } from 'vue-router'
import { ElMessage, ElMessageBox, type UploadRequestOptions } from 'element-plus'
import { ArrowLeft, Delete, Download, Upload } from '@element-plus/icons-vue'
import EditorEmail from '../../components/email/EditorEmail.vue'
import RigaConCampi from '../../components/email/RigaConCampi.vue'
import {
  MAX_ALLEGATO, anteprimaModello, caricaAllegato, dettaglioModello, eliminaAllegato, provaModello, ripristinaModello,
  salvaModello, scaricaAllegato, type Anteprima, type ModelloEmailDettaglio, type TestoEmail,
} from '../../modelliEmail'

const props = defineProps<{ codice: string }>()
const router = useRouter()

const modello = ref<ModelloEmailDettaglio | null>(null)
const testo = ref<TestoEmail | null>(null)
const attivo = ref(true)
const salvato = ref('') // firma dell'ultimo stato salvato, per l'avviso "modifiche non salvate"
const caricamento = ref(false)
const errore = ref('')
const erroreSalva = ref('')
const salvando = ref(false)

const firma = () => JSON.stringify([testo.value, attivo.value])
const modificato = computed(() => testo.value !== null && firma() !== salvato.value)

async function carica() {
  caricamento.value = true
  errore.value = ''
  try {
    const m = await dettaglioModello(props.codice)
    modello.value = m
    testo.value = { ...m.testo }
    attivo.value = m.attivo
    salvato.value = firma()
  } catch (e) { errore.value = e instanceof Error ? e.message : 'Errore di caricamento.' }
  finally { caricamento.value = false }
}
onMounted(carica)

const campi = computed(() => modello.value?.campi ?? [])
const campiOggetto = computed(() => campi.value.filter(c => c.tipo === 'Testo' || c.tipo === 'Indirizzo'))
const campiTesto = computed(() => campi.value.filter(c => c.tipo === 'Testo'))
const campiIndirizzo = computed(() => campi.value.filter(c => c.tipo === 'Indirizzo'))
const obbligatori = computed(() => campi.value.filter(c => c.obbligatorio).map(c => c.etichetta))

// Elenco dei campi utilizzabili, con inserimento nel testo al punto del cursore.
const editorCorpo = ref<InstanceType<typeof EditorEmail> | null>(null)
const tipoCampo: Record<string, string> = { Testo: 'Testo', Link: 'Link', Blocco: 'Elenco/tabella', Indirizzo: 'Indirizzo email' }
const usatoNelTesto = (chiave: string) => {
  const t = testo.value
  return !!t && [t.mittenteIndirizzo, t.mittenteNome, t.rispondiA, t.a, t.cc, t.ccn, t.oggetto, t.corpo].some(x => x?.includes(`{{${chiave}}}`))
}
// Drag and drop: l'HTML trascinato è quello che l'editor riconosce come etichetta (o link), inserito dove si rilascia.
function trascina(e: DragEvent, c: { chiave: string; tipo: string }) {
  if (!e.dataTransfer) return
  const html = c.tipo === 'Link' ? `<a href="{{${c.chiave}}}">clicca qui</a>` : `<span data-campo="${c.chiave}"></span>`
  e.dataTransfer.setData('text/html', html)
  e.dataTransfer.setData('text/plain', `{{${c.chiave}}}`)
  e.dataTransfer.effectAllowed = 'copy'
}
function inserisciNelTesto(c: { chiave: string; etichetta: string; tipo: string }) {
  if (c.tipo === 'Link') editorCorpo.value?.inserisciLink(c.chiave, 'clicca qui')
  else editorCorpo.value?.inserisci(c.chiave)
}

async function salva() {
  if (!testo.value) return
  salvando.value = true
  erroreSalva.value = ''
  try {
    await salvaModello(props.codice, testo.value, attivo.value)
    salvato.value = firma()
    ElMessage.success('Modello salvato.')
    await carica()
  } catch (e) { erroreSalva.value = e instanceof Error ? e.message : 'Salvataggio non riuscito.' }
  finally { salvando.value = false }
}

async function ripristina() {
  try {
    await ElMessageBox.confirm('Il testo tornerà quello originale e le modifiche andranno perse. Gli allegati restano.', 'Ripristina originale',
      { confirmButtonText: 'Ripristina', cancelButtonText: 'Annulla', type: 'warning' })
  } catch { return }
  try {
    await ripristinaModello(props.codice)
    await carica()
    ElMessage.success('Testo originale ripristinato.')
  } catch (e) { ElMessage.error(e instanceof Error ? e.message : 'Ripristino non riuscito.') }
}

// Anteprima con valori di esempio o con una richiesta reale (ID).
const dlgAnteprima = ref(false)
const anteprima = ref<Anteprima | null>(null)
const incidentId = ref('')
const erroreAnteprima = ref('')
const idValido = (s: string) => /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(s.trim())

async function aggiornaAnteprima() {
  erroreAnteprima.value = ''
  if (incidentId.value.trim() && !idValido(incidentId.value)) { erroreAnteprima.value = 'ID richiesta non valido.'; return }
  try { anteprima.value = await anteprimaModello(props.codice, testo.value, incidentId.value.trim() || null) }
  catch (e) { anteprima.value = null; erroreAnteprima.value = e instanceof Error ? e.message : 'Anteprima non riuscita.' }
}
async function apriAnteprima() { dlgAnteprima.value = true; await aggiornaAnteprima() }

// Invio di prova
const dlgProva = ref(false)
const indirizzoProva = ref('')
const inviando = ref(false)
async function inviaProva() {
  inviando.value = true
  try {
    const r = await provaModello(props.codice, testo.value, incidentId.value.trim() && idValido(incidentId.value) ? incidentId.value.trim() : null, indirizzoProva.value)
    ElMessage.success(`Email di prova inviata a ${r.destinatari.join(', ')}.`)
    dlgProva.value = false
  } catch (e) { ElMessage.error(e instanceof Error ? e.message : 'Invio non riuscito.') }
  finally { inviando.value = false }
}

// Allegati
async function carica_allegato(o: UploadRequestOptions) {
  if (o.file.size > MAX_ALLEGATO) { ElMessage.error('Il file supera 10 MB.'); return }
  try { await caricaAllegato(props.codice, o.file); await carica(); ElMessage.success('Allegato caricato.') }
  catch (e) { ElMessage.error(e instanceof Error ? e.message : 'Caricamento non riuscito.') }
}
async function elimina(id: string, nome: string) {
  try { await ElMessageBox.confirm(`Eliminare l'allegato «${nome}»?`, 'Elimina allegato', { confirmButtonText: 'Elimina', cancelButtonText: 'Annulla', type: 'warning' }) }
  catch { return }
  try { await eliminaAllegato(props.codice, id); await carica() }
  catch (e) { ElMessage.error(e instanceof Error ? e.message : 'Eliminazione non riuscita.') }
}
async function scarica(id: string, nome: string) {
  try {
    const url = URL.createObjectURL(await scaricaAllegato(props.codice, id))
    const a = document.createElement('a')
    a.href = url
    a.download = nome
    a.click()
    setTimeout(() => URL.revokeObjectURL(url), 10000)
  } catch (e) { ElMessage.error(e instanceof Error ? e.message : 'Download non riuscito.') }
}
const kb = (n: number) => n < 1024 * 1024 ? `${Math.ceil(n / 1024)} KB` : `${(n / 1024 / 1024).toFixed(1)} MB`

onBeforeRouteLeave(async () => {
  if (!modificato.value) return true
  try {
    await ElMessageBox.confirm('Ci sono modifiche non salvate. Uscire comunque?', 'Modifiche non salvate',
      { confirmButtonText: 'Esci senza salvare', cancelButtonText: 'Resta', type: 'warning' })
    return true
  } catch { return false }
})
</script>

<template>
  <div class="pagina" v-loading="caricamento">
    <el-button text :icon="ArrowLeft" @click="router.push({ name: 'modelli-email' })">Modelli email</el-button>
    <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" />

    <template v-if="modello && testo">
      <div class="testata">
        <div>
          <h1>{{ modello.nome }}</h1>
          <p class="sotto">{{ modello.descrizione }}</p>
        </div>
        <el-switch v-model="attivo" active-text="Attivo" inactive-text="Disattivato" inline-prompt style="--el-switch-on-color: var(--el-color-success)" />
      </div>
      <el-alert v-if="!attivo" type="warning" :closable="false" show-icon title="Modello disattivato: quando il sistema dovrebbe inviarlo, l'email non parte." />

      <el-form label-position="top" class="form">
        <div class="colonne">
          <el-form-item label="Mittente (indirizzo)"><RigaConCampi v-model="testo.mittenteIndirizzo" :campi="campiIndirizzo" /></el-form-item>
          <el-form-item label="Mittente (nome mostrato)"><RigaConCampi v-model="testo.mittenteNome" :campi="campiTesto" /></el-form-item>
          <el-form-item label="Rispondi a"><RigaConCampi v-model="testo.rispondiA" :campi="campiIndirizzo" /></el-form-item>
          <el-form-item label="A (più indirizzi separati da ;)"><RigaConCampi v-model="testo.a" :campi="campiIndirizzo" /></el-form-item>
          <el-form-item label="Cc"><RigaConCampi v-model="testo.cc" :campi="campiIndirizzo" /></el-form-item>
          <el-form-item label="Ccn (copia nascosta)"><RigaConCampi v-model="testo.ccn" :campi="campiIndirizzo" /></el-form-item>
        </div>
        <div class="opzioni">
          <el-checkbox v-model="testo.ccnGenerale">Aggiungi la copia nascosta generale</el-checkbox>
          <el-checkbox v-model="testo.unaPerDestinatario">Un'email separata per ogni destinatario in "A"</el-checkbox>
        </div>
        <el-form-item label="Oggetto"><RigaConCampi v-model="testo.oggetto" :campi="campiOggetto" /></el-form-item>
        <el-form-item label="Testo">
          <EditorEmail ref="editorCorpo" v-model="testo.corpo" :campi="campi" class="pieno" />
          <div v-if="obbligatori.length" class="nota">Campi obbligatori: {{ obbligatori.join(', ') }}.</div>
        </el-form-item>

        <el-form-item label="Campi disponibili per questo modello">
          <el-table :data="campi" size="small" class="pieno" border>
            <el-table-column label="Campo" min-width="200">
              <template #default="{ row }">
                <span class="trascinabile" draggable="true" title="Trascina nel testo, nell'oggetto o nei destinatari" @dragstart="trascina($event, row)">
                  <el-tag size="small" disable-transitions>⠿ {{ row.etichetta }}</el-tag>
                </span>
                <el-tag v-if="row.obbligatorio" size="small" type="danger" effect="plain" class="spazio-sx">obbligatorio</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="Tipo" width="140">
              <template #default="{ row }">{{ tipoCampo[row.tipo] ?? row.tipo }}</template>
            </el-table-column>
            <el-table-column label="Esempio" min-width="200">
              <template #default="{ row }"><span class="nota">{{ row.tipo === 'Blocco' ? '(costruito dal sistema)' : row.esempio }}</span></template>
            </el-table-column>
            <el-table-column label="Nel modello" width="110" align="center">
              <template #default="{ row }"><span v-if="usatoNelTesto(row.chiave)">✓</span></template>
            </el-table-column>
            <el-table-column width="130" align="right">
              <template #default="{ row }">
                <el-button size="small" text type="primary" @click="inserisciNelTesto(row)">
                  {{ row.tipo === 'Link' ? 'Inserisci link' : 'Inserisci' }}
                </el-button>
              </template>
            </el-table-column>
          </el-table>
          <div class="nota">Trascina un campo dove vuoi (testo, oggetto, destinatari), oppure usa "Inserisci" per aggiungerlo dove si trova il cursore nel testo. Le etichette già nel testo si possono spostare trascinandole.</div>
        </el-form-item>

        <el-form-item label="Allegati (inviati con ogni email di questo modello, max 10 MB ciascuno)">
          <div class="pieno">
            <div v-for="a in modello.allegati" :key="a.id" class="allegato">
              <span>{{ a.nomeFile }} <small>({{ kb(a.dimensione) }})</small></span>
              <span>
                <el-button size="small" text :icon="Download" @click="scarica(a.id, a.nomeFile)">Scarica</el-button>
                <el-button size="small" text type="danger" :icon="Delete" @click="elimina(a.id, a.nomeFile)">Elimina</el-button>
              </span>
            </div>
            <el-upload :show-file-list="false" :http-request="carica_allegato">
              <el-button size="small" :icon="Upload">Aggiungi allegato</el-button>
            </el-upload>
          </div>
        </el-form-item>
      </el-form>

      <el-alert v-if="erroreSalva" :title="erroreSalva" type="error" show-icon class="errore" @close="erroreSalva = ''" />
      <div class="azioni">
        <el-button @click="apriAnteprima">Anteprima</el-button>
        <el-button @click="dlgProva = true">Invia prova</el-button>
        <el-button type="warning" plain @click="ripristina">Ripristina originale</el-button>
        <span class="spazio" />
        <span v-if="modificato" class="nota">Modifiche non salvate</span>
        <el-button type="primary" :loading="salvando" :disabled="!modificato" @click="salva">Salva</el-button>
      </div>
    </template>

    <el-dialog v-model="dlgAnteprima" title="Anteprima" width="760px" top="4vh">
      <div class="riga-ant">
        <el-input v-model="incidentId" placeholder="ID di una richiesta reale (facoltativo)" clearable style="max-width: 380px" />
        <el-button @click="aggiornaAnteprima">Aggiorna</el-button>
      </div>
      <el-alert v-if="erroreAnteprima" :title="erroreAnteprima" type="error" :closable="false" />
      <template v-if="anteprima">
        <p class="meta"><strong>A:</strong> {{ anteprima.a.join(', ') }}<span v-if="anteprima.cc.length"> · <strong>Cc:</strong> {{ anteprima.cc.join(', ') }}</span></p>
        <p class="meta"><strong>Oggetto:</strong> {{ anteprima.oggetto }}</p>
        <iframe class="ant" :srcdoc="anteprima.html" sandbox="" title="Anteprima email" />
      </template>
    </el-dialog>

    <el-dialog v-model="dlgProva" title="Invia prova" width="440px">
      <p>L'email parte solo all'indirizzo indicato, con l'oggetto preceduto da [PROVA]. Usa le modifiche non ancora salvate.</p>
      <el-input v-model="indirizzoProva" placeholder="nome@assoaste.it" @keyup.enter="inviaProva" />
      <template #footer>
        <el-button @click="dlgProva = false">Annulla</el-button>
        <el-button type="primary" :loading="inviando" :disabled="!indirizzoProva.trim()" @click="inviaProva">Invia</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.pagina { padding: 20px; max-width: 1100px; }
.testata { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; }
.sotto { color: var(--el-text-color-secondary); margin-top: -6px; }
.form { margin-top: 12px; }
.colonne { display: grid; grid-template-columns: repeat(auto-fill, minmax(320px, 1fr)); column-gap: 16px; }
.opzioni { display: flex; flex-wrap: wrap; gap: 4px 24px; margin-bottom: 14px; }
.pieno { width: 100%; }
.spazio-sx { margin-left: 6px; }
.trascinabile { cursor: grab; display: inline-block; }
.trascinabile:active { cursor: grabbing; }
.nota { color: var(--el-text-color-secondary); font-size: 13px; }
.allegato { display: flex; justify-content: space-between; align-items: center; padding: 2px 0; border-bottom: 1px solid var(--el-border-color-lighter); }
.azioni { display: flex; align-items: center; gap: 8px; position: sticky; bottom: 0; padding: 12px 0; background: var(--el-bg-color-page); }
.spazio { flex: 1; }
.errore { margin-bottom: 8px; }
.riga-ant { display: flex; gap: 8px; margin-bottom: 10px; }
.meta { margin: 4px 0; }
.ant { width: 100%; height: 62vh; border: 1px solid var(--el-border-color); border-radius: 4px; background: #fff; }
</style>
