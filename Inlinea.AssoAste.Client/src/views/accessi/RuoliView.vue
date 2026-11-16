<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { ElMessageBox } from 'element-plus'
import { Plus } from '@element-plus/icons-vue'
import { api, type PermessoCatalogo, type RuoloAccesso, type RuoloInput } from '../../api'
import { useAuth } from '../../stores/auth'
import { verificaRotta } from '../../router'

const auth = useAuth()

const ruoli = ref<RuoloAccesso[]>([])
const catalogo = ref<PermessoCatalogo[]>([])
const caricamento = ref(false)
const errore = ref('')
let seq = 0

async function carica() {
  const mio = ++seq
  caricamento.value = true
  errore.value = ''
  try {
    const [r, p] = await Promise.all([api<RuoloAccesso[]>('/api/accessi/ruoli'), api<PermessoCatalogo[]>('/api/accessi/permessi')])
    if (mio !== seq) return // risposta superata da una richiesta più recente
    ruoli.value = r
    catalogo.value = p
  } catch (e) {
    if (mio === seq) errore.value = e instanceof Error ? e.message : 'Errore di caricamento.'
  } finally {
    if (mio === seq) caricamento.value = false
  }
}

onMounted(carica)
onBeforeUnmount(() => { seq++ })

// permessi raggruppati per area, nell'ordine del catalogo
const gruppi = computed(() => {
  const m = new Map<string, PermessoCatalogo[]>()
  for (const p of catalogo.value) m.set(p.gruppo, [...(m.get(p.gruppo) ?? []), p])
  return [...m].map(([nome, permessi]) => ({ nome, permessi }))
})
const etichetta = (codice: string) => catalogo.value.find(p => p.codice === codice)?.etichetta ?? codice

const salvando = ref(false)
const dlg = ref(false)
const idSel = ref<string | null>(null) // null = nuovo ruolo
const soloLettura = ref(false) // ruoli di sistema: il Backend rifiuta ogni modifica (409)
let nomeOriginale: string | null = null // nome del ruolo prima della modifica (me.ruoli contiene i nomi)
const nome = ref('')
const descrizione = ref('')
const permessiSel = ref<string[]>([])
const erroreDlg = ref('')
const erroreElimina = ref('')

function apri(r: RuoloAccesso | null) {
  idSel.value = r?.id ?? null
  nomeOriginale = r?.nome ?? null
  soloLettura.value = !!r?.sistema
  nome.value = r?.nome ?? ''
  descrizione.value = r?.descrizione ?? ''
  permessiSel.value = r ? [...r.permessi] : []
  erroreDlg.value = ''
  dlg.value = true
}

function tuttiDelGruppo(g: { permessi: PermessoCatalogo[] }) { return g.permessi.every(p => permessiSel.value.includes(p.codice)) }
function impostaGruppo(g: { permessi: PermessoCatalogo[] }, on: boolean) {
  const codici = g.permessi.map(p => p.codice)
  permessiSel.value = on ? [...new Set([...permessiSel.value, ...codici])] : permessiSel.value.filter(c => !codici.includes(c))
}

async function salva() {
  if (salvando.value || soloLettura.value) return
  if (!nome.value.trim()) { erroreDlg.value = 'Nome obbligatorio.'; return }
  salvando.value = true
  erroreDlg.value = ''
  try {
    const body: RuoloInput = { nome: nome.value.trim(), descrizione: descrizione.value.trim() || null, permessi: permessiSel.value }
    await api(idSel.value ? `/api/accessi/ruoli/${idSel.value}` : '/api/accessi/ruoli', { method: idSel.value ? 'PUT' : 'POST', body: JSON.stringify(body) })
    dlg.value = false
    await carica()
    // aggiornamento silenzioso del profilo solo se il ruolo modificato è tra i ruoli dell'utente corrente
    if (nomeOriginale && auth.me?.ruoli.includes(nomeOriginale)) {
      await auth.aggiorna()
      await verificaRotta()
    }
  } catch (e) {
    erroreDlg.value = e instanceof Error ? e.message : 'Errore di salvataggio.'
  } finally {
    salvando.value = false
  }
}

async function elimina(r: RuoloAccesso) {
  if (salvando.value) return
  erroreElimina.value = ''
  try {
    await ElMessageBox.confirm(`Eliminare il ruolo "${r.nome}"?`, 'Conferma', { type: 'warning', confirmButtonText: 'Elimina', cancelButtonText: 'Annulla' })
  } catch { return }
  salvando.value = true
  try {
    await api(`/api/accessi/ruoli/${r.id}`, { method: 'DELETE' })
    await carica()
  } catch (e) {
    erroreElimina.value = e instanceof Error ? e.message : 'Errore di eliminazione.'
  } finally {
    salvando.value = false
  }
}
</script>

<template>
  <div class="testata-pagina">
    <h1>Ruoli e permessi</h1>
    <el-button type="primary" :icon="Plus" :disabled="caricamento || !catalogo.length" @click="apri(null)">Nuovo ruolo</el-button>
  </div>

  <el-alert title="Le modifiche a ruoli e permessi valgono entro circa un minuto (cache dei permessi)." type="info" show-icon :closable="false" class="spazio" />
  <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="spazio" />
  <el-alert v-if="erroreElimina" :title="erroreElimina" type="error" show-icon class="spazio" @close="erroreElimina = ''" />

  <el-card shadow="never">
    <el-table v-loading="caricamento" :data="ruoli" row-key="id" empty-text="Nessun ruolo.">
      <el-table-column label="Nome" min-width="160">
        <template #default="{ row }">{{ row.nome }} <el-tag v-if="row.sistema" type="info" size="small">Sistema</el-tag></template>
      </el-table-column>
      <el-table-column label="Descrizione" min-width="240"><template #default="{ row }">{{ row.descrizione || '—' }}</template></el-table-column>
      <el-table-column label="Permessi" width="110"><template #default="{ row }">{{ row.permessi.length }}</template></el-table-column>
      <el-table-column width="200" align="right">
        <template #default="{ row }">
          <el-button v-if="row.sistema" size="small" @click="apri(row)">Visualizza</el-button>
          <template v-else>
            <el-button size="small" :disabled="salvando" @click="apri(row)">Modifica</el-button>
            <el-button size="small" type="danger" plain :disabled="salvando" @click="elimina(row)">Elimina</el-button>
          </template>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dlg" :title="soloLettura ? `Ruolo ${nome}` : idSel ? 'Modifica ruolo' : 'Nuovo ruolo'" width="36rem">
    <el-alert v-if="soloLettura" title="Ruolo di sistema: non è modificabile né eliminabile." type="info" show-icon :closable="false" class="spazio" />
    <el-alert v-if="erroreDlg" :title="erroreDlg" type="error" show-icon :closable="false" class="spazio" />
    <el-form label-position="top" :disabled="soloLettura" @submit.prevent="salva">
      <el-form-item label="Nome" required><el-input v-model="nome" maxlength="100" /></el-form-item>
      <el-form-item label="Descrizione"><el-input v-model="descrizione" type="textarea" :rows="2" /></el-form-item>
      <el-form-item label="Permessi">
        <div v-for="g in gruppi" :key="g.nome" class="gruppo">
          <el-checkbox :model-value="tuttiDelGruppo(g)" :disabled="soloLettura" @change="(v: string | number | boolean) => impostaGruppo(g, v === true)">
            <strong>{{ g.nome }}</strong> (seleziona tutti)
          </el-checkbox>
          <el-checkbox-group v-model="permessiSel" :disabled="soloLettura" class="elenco">
            <el-checkbox v-for="p in g.permessi" :key="p.codice" :value="p.codice" :label="p.etichetta" />
          </el-checkbox-group>
        </div>
        <!-- permessi del ruolo non presenti nel catalogo (non dovrebbe accadere): visibili, non si perdono in silenzio -->
        <div v-for="c in permessiSel.filter(c => !catalogo.some(p => p.codice === c))" :key="c">{{ etichetta(c) }}</div>
      </el-form-item>
    </el-form>
    <template #footer>
      <el-button :disabled="salvando" @click="dlg = false">{{ soloLettura ? 'Chiudi' : 'Annulla' }}</el-button>
      <el-button v-if="!soloLettura" type="primary" :loading="salvando" @click="salva">Salva</el-button>
    </template>
  </el-dialog>
</template>

<style scoped>
.testata-pagina { display: flex; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
.spazio { margin-bottom: 1rem; }
.gruppo { width: 100%; margin-bottom: 0.75rem; }
.elenco { display: flex; flex-direction: column; align-items: flex-start; padding-left: 1.5rem; }
</style>
