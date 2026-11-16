<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { ElMessageBox } from 'element-plus'
import { Plus } from '@element-plus/icons-vue'
import { api, type RuoloAccesso, type UtenteAccesso } from '../../api'
import { useAuth } from '../../stores/auth'
import { verificaRotta } from '../../router'

const auth = useAuth()

const utenti = ref<UtenteAccesso[]>([])
const ruoli = ref<RuoloAccesso[]>([])
const caricamento = ref(false)
const errore = ref('')
let seq = 0

async function carica() {
  const mio = ++seq
  caricamento.value = true
  errore.value = ''
  try {
    const [u, r] = await Promise.all([api<UtenteAccesso[]>('/api/accessi/utenti'), api<RuoloAccesso[]>('/api/accessi/ruoli')])
    if (mio !== seq) return // risposta superata da una richiesta più recente
    utenti.value = u
    ruoli.value = r
  } catch (e) {
    if (mio === seq) errore.value = e instanceof Error ? e.message : 'Errore di caricamento.'
  } finally {
    if (mio === seq) caricamento.value = false
  }
}

onMounted(carica)
onBeforeUnmount(() => { seq++ })

const nomeRuolo = (id: string) => ruoli.value.find(r => r.id === id)?.nome ?? id
const dataOra = (s: string | null) => (s ? new Date(s).toLocaleString('it-IT') : '—')
const eMio = (u: { account: string }) => u.account.toLowerCase() === auth.me?.account.toLowerCase()

const salvando = ref(false)

/** Dopo una modifica: si rilegge l'elenco; se riguarda l'utente corrente si aggiorna il profilo in silenzio e si esce dalla pagina se serve. */
async function dopoModifica(u: { account: string } | null) {
  await carica()
  if (u && eMio(u)) {
    await auth.aggiorna()
    await verificaRotta()
  }
}

// --- modifica ruoli ---
const dlgRuoli = ref(false)
const utenteSel = ref<UtenteAccesso | null>(null)
const ruoliSel = ref<string[]>([])
const erroreRuoli = ref('')

function apriRuoli(u: UtenteAccesso) {
  utenteSel.value = u
  ruoliSel.value = [...u.ruoloIds]
  erroreRuoli.value = ''
  dlgRuoli.value = true
}

async function salvaRuoli() {
  if (salvando.value || !utenteSel.value) return
  salvando.value = true
  erroreRuoli.value = ''
  try {
    await api(`/api/accessi/utenti/${utenteSel.value.id}/ruoli`, { method: 'PUT', body: JSON.stringify({ ruoloIds: ruoliSel.value }) })
    dlgRuoli.value = false
    await dopoModifica(utenteSel.value)
  } catch (e) {
    erroreRuoli.value = e instanceof Error ? e.message : 'Errore di salvataggio.'
  } finally {
    salvando.value = false
  }
}

// --- attivo ---
const erroreAttivo = ref('')

async function cambiaAttivo(u: UtenteAccesso, attivo: boolean) {
  if (salvando.value) return
  erroreAttivo.value = ''
  if (!attivo) {
    try {
      await ElMessageBox.confirm(eMio(u) ? 'Stai per disattivare te stesso: perderai l\'accesso al back-office. Continuare?' : `Disattivare l'utente ${u.account}? Non potrà più accedere.`, 'Conferma', { type: 'warning', confirmButtonText: 'Disattiva', cancelButtonText: 'Annulla' })
    } catch { return }
  }
  salvando.value = true
  try {
    await api(`/api/accessi/utenti/${u.id}/attivo`, { method: 'PUT', body: JSON.stringify({ attivo }) })
    await dopoModifica(u)
  } catch (e) {
    erroreAttivo.value = e instanceof Error ? e.message : 'Errore di salvataggio.'
  } finally {
    salvando.value = false
  }
}

// --- visualizza come ---
async function visualizzaCome(u: UtenteAccesso) {
  if (salvando.value) return
  erroreAttivo.value = ''
  try {
    await ElMessageBox.confirm(`Stai per visualizzare il back-office come ${u.nomeVisualizzato || u.account}. Vedrai ciò che vede lui e le azioni di scrittura che esegui risulteranno fatte da questo utente (saranno comunque registrate a tuo nome nel log). Continuare?`, 'Visualizza come', { type: 'warning', confirmButtonText: 'Visualizza come', cancelButtonText: 'Annulla' })
  } catch { return }
  salvando.value = true
  try {
    await auth.visualizzaCome(u.account) // al successo il profilo cambia e la pagina viene lasciata
  } catch (e) {
    erroreAttivo.value = e instanceof Error ? e.message : 'Impossibile visualizzare come questo utente.'
  } finally {
    salvando.value = false
  }
}

// --- preautorizzazione ---
const dlgPre = ref(false)
const account = ref('')
const ruoliPre = ref<string[]>([])
const errorePre = ref('')

function apriPre() {
  account.value = ''
  // default: ruolo di sistema "User", se presente
  ruoliPre.value = ruoli.value.filter(r => r.sistema && r.nome === 'User').map(r => r.id)
  errorePre.value = ''
  dlgPre.value = true
}

// Il Backend richiede solo un account non vuoto; qui si segnala in più il formato atteso DOMINIO\utente (solo avviso, non blocca).
const formatoAtteso = computed(() => /^[^\\\s]+\\[^\\\s]+$/.test(account.value.trim()))

async function preautorizza() {
  if (salvando.value) return
  if (!account.value.trim()) { errorePre.value = 'Account obbligatorio.'; return }
  salvando.value = true
  errorePre.value = ''
  try {
    await api('/api/accessi/utenti', { method: 'POST', body: JSON.stringify({ account: account.value.trim(), ruoloIds: ruoliPre.value }) })
    dlgPre.value = false
    await carica()
  } catch (e) {
    errorePre.value = e instanceof Error ? e.message : 'Errore di salvataggio.'
  } finally {
    salvando.value = false
  }
}
</script>

<template>
  <div class="testata-pagina">
    <h1>Utenti e accessi</h1>
    <el-button type="primary" :icon="Plus" :disabled="caricamento" @click="apriPre">Preautorizza account</el-button>
  </div>

  <el-alert title="Le modifiche a ruoli e permessi valgono entro circa un minuto (cache dei permessi)." type="info" show-icon :closable="false" class="spazio" />
  <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="spazio" />
  <el-alert v-if="erroreAttivo" :title="erroreAttivo" type="error" show-icon class="spazio" @close="erroreAttivo = ''" />

  <el-card shadow="never">
    <el-table v-loading="caricamento" :data="utenti" row-key="id" empty-text="Nessun utente.">
      <el-table-column prop="account" label="Account" min-width="180" />
      <el-table-column label="Nome" min-width="160"><template #default="{ row }">{{ row.nomeVisualizzato || '—' }}</template></el-table-column>
      <el-table-column label="Ruoli" min-width="180">
        <template #default="{ row }">
          <el-tag v-for="id in row.ruoloIds" :key="id" class="tag">{{ nomeRuolo(id) }}</el-tag>
          <template v-if="!row.ruoloIds.length">—</template>
        </template>
      </el-table-column>
      <el-table-column label="Attivo" width="90">
        <template #default="{ row }">
          <el-switch :model-value="row.attivo" :disabled="salvando" :aria-label="`Attivo: ${row.account}`" @change="(v: string | number | boolean) => cambiaAttivo(row, v === true)" />
        </template>
      </el-table-column>
      <el-table-column label="Ultimo accesso" width="170"><template #default="{ row }">{{ dataOra(row.ultimoAccesso) }}</template></el-table-column>
      <el-table-column :width="auth.can('accessi.impersona') ? 280 : 140" align="right">
        <template #default="{ row }">
          <el-button size="small" :disabled="salvando" @click="apriRuoli(row)">Modifica ruoli</el-button>
          <el-button v-if="auth.can('accessi.impersona')" size="small" :disabled="salvando || auth.impersonando || eMio(row) || !row.attivo" @click="visualizzaCome(row)">Visualizza come</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dlgRuoli" :title="`Ruoli di ${utenteSel?.account ?? ''}`" width="28rem">
    <el-alert v-if="utenteSel && eMio(utenteSel)" title="Stai modificando i tuoi stessi ruoli: potresti perdere l'accesso a questa sezione." type="warning" show-icon :closable="false" class="spazio" />
    <el-alert v-if="erroreRuoli":title="erroreRuoli" type="error" show-icon :closable="false" class="spazio" />
    <el-checkbox-group v-model="ruoliSel" class="elenco">
      <el-checkbox v-for="r in ruoli" :key="r.id" :value="r.id" :label="r.nome" />
    </el-checkbox-group>
    <template #footer>
      <el-button :disabled="salvando" @click="dlgRuoli = false">Annulla</el-button>
      <el-button type="primary" :loading="salvando" @click="salvaRuoli">Salva</el-button>
    </template>
  </el-dialog>

  <el-dialog v-model="dlgPre" title="Preautorizza account" width="28rem">
    <el-alert v-if="errorePre" :title="errorePre" type="error" show-icon :closable="false" class="spazio" />
    <el-form label-position="top" @submit.prevent="preautorizza">
      <el-form-item label="Account (DOMINIO\utente)">
        <el-input v-model="account" placeholder="DOMINIO\utente" />
        <div v-if="account.trim() && !formatoAtteso" class="avviso">Formato atteso: DOMINIO\utente.</div>
      </el-form-item>
      <el-form-item label="Ruoli">
        <el-checkbox-group v-model="ruoliPre" class="elenco">
          <el-checkbox v-for="r in ruoli" :key="r.id" :value="r.id" :label="r.nome" />
        </el-checkbox-group>
      </el-form-item>
    </el-form>
    <template #footer>
      <el-button :disabled="salvando" @click="dlgPre = false">Annulla</el-button>
      <el-button type="primary" :loading="salvando" @click="preautorizza">Preautorizza</el-button>
    </template>
  </el-dialog>
</template>

<style scoped>
.testata-pagina { display: flex; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
.spazio { margin-bottom: 1rem; }
.tag { margin: 0 0.35rem 0.25rem 0; }
.elenco { display: flex; flex-direction: column; align-items: flex-start; }
.avviso { color: var(--el-color-warning); font-size: 0.8rem; }
</style>
