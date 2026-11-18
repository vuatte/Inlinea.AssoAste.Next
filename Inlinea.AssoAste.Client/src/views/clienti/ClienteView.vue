<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { ArrowLeft } from '@element-plus/icons-vue'
import { api, etichetta, type ClienteInput, type SchedaCliente } from '../../api'
import { useAuth } from '../../stores/auth'

const props = defineProps<{ id: string }>()
const router = useRouter()
const auth = useAuth()
const caricamento = ref(true)
const s = ref<SchedaCliente | null>(null)
const errore = ref('')
const modifica = ref(false)
const form = ref<ClienteInput | null>(null)
const erroreForm = ref('')
const invio = ref(false)

const messaggio = (e: unknown) => (e instanceof Error ? e.message : 'Operazione non riuscita.')

async function carica() {
  caricamento.value = true
  errore.value = ''
  modifica.value = false
  try { s.value = await api<SchedaCliente>(`/api/clienti/${props.id}`) } catch (e) { errore.value = messaggio(e) } finally { caricamento.value = false }
}
watch(() => props.id, carica, { immediate: true })

function apriModifica() {
  // Copia dei soli campi modificabili: id e daCrm non vanno nel PUT.
  const { id: _id, daCrm: _daCrm, ...dati } = s.value!.contatto
  form.value = { ...dati }
  erroreForm.value = ''
  modifica.value = true
}

async function salva() {
  invio.value = true
  erroreForm.value = ''
  try {
    s.value = await api<SchedaCliente>(`/api/clienti/${props.id}`, { method: 'PUT', body: JSON.stringify(form.value) })
    modifica.value = false
    ElMessage.success('Dati salvati')
  } catch (e) { erroreForm.value = messaggio(e) } finally { invio.value = false }
}

const nominativo = computed(() => s.value ? [s.value.contatto.cognome, s.value.contatto.nome, s.value.contatto.ragioneSociale].filter(Boolean).join(' ') || 'Cliente' : '')
const indirizzo = computed(() => {
  const c = s.value?.contatto
  return c ? [c.indirizzo, [c.cap, c.comune, c.provincia && `(${c.provincia})`].filter(Boolean).join(' ')].filter(Boolean).join(', ') : ''
})
const val = (v: string | null | undefined) => v || '—'
const data = (v: string) => new Date(v).toLocaleDateString('it-IT')
const indietro = () => (window.history.state?.back ? router.back() : router.push({ name: 'richieste' }))

// Campi del form (tipoCliente non è modificabile qui: codice CRM senza etichette, viene rimandato invariato).
const campi: [keyof ClienteInput, string][] = [
  ['cognome', 'Cognome'], ['nome', 'Nome'], ['ragioneSociale', 'Ragione sociale'], ['codiceFiscale', 'Codice fiscale'],
  ['partitaIva', 'Partita IVA'], ['codiceSdi', 'Codice SDI'], ['email', 'E-mail'], ['pec', 'PEC'], ['cellulare', 'Cellulare'],
  ['telefono', 'Telefono'], ['indirizzo', 'Indirizzo'], ['comune', 'Comune'], ['cap', 'CAP'], ['provincia', 'Provincia'],
]
</script>

<template>
  <div v-loading="caricamento" class="pagina">
    <el-button text :icon="ArrowLeft" @click="indietro">Indietro</el-button>
    <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="errore" />

    <template v-if="s">
      <div class="testata">
        <h1>{{ nominativo }}
          <el-tag v-if="!s.contatto.attivo" type="info" class="tag">Disattivato</el-tag>
          <el-tag v-if="s.contatto.daCrm" type="info" effect="plain" class="tag">Importato dal CRM</el-tag>
        </h1>
        <el-button v-if="auth.can('clienti.modifica') && !modifica" type="primary" @click="apriModifica">Modifica</el-button>
      </div>

      <div class="griglia">
        <el-card shadow="never">
          <template #header>Anagrafica</template>
          <el-form v-if="modifica && form" label-position="top" @submit.prevent="salva">
            <el-alert v-if="erroreForm" :title="erroreForm" type="error" show-icon :closable="false" class="errore" />
            <div class="campi">
              <el-form-item v-for="[k, etichetta] in campi" :key="k" :label="etichetta">
                <el-input v-model="(form[k] as string | null)" clearable />
              </el-form-item>
            </div>
            <el-form-item><el-checkbox v-model="form.attivo">Attivo</el-checkbox></el-form-item>
            <div class="azioni">
              <el-button :disabled="invio" @click="modifica = false">Annulla</el-button>
              <el-button type="primary" native-type="submit" :loading="invio">Salva</el-button>
            </div>
          </el-form>
          <el-descriptions v-else :column="2" border>
            <el-descriptions-item label="Cognome">{{ val(s.contatto.cognome) }}</el-descriptions-item>
            <el-descriptions-item label="Nome">{{ val(s.contatto.nome) }}</el-descriptions-item>
            <el-descriptions-item label="Ragione sociale">{{ val(s.contatto.ragioneSociale) }}</el-descriptions-item>
            <el-descriptions-item label="Codice fiscale">{{ val(s.contatto.codiceFiscale) }}</el-descriptions-item>
            <el-descriptions-item label="Partita IVA">{{ val(s.contatto.partitaIva) }}</el-descriptions-item>
            <el-descriptions-item label="Codice SDI">{{ val(s.contatto.codiceSdi) }}</el-descriptions-item>
            <el-descriptions-item label="E-mail"><a v-if="s.contatto.email" :href="`mailto:${s.contatto.email}`">{{ s.contatto.email }}</a><template v-else>—</template></el-descriptions-item>
            <el-descriptions-item label="PEC"><a v-if="s.contatto.pec" :href="`mailto:${s.contatto.pec}`">{{ s.contatto.pec }}</a><template v-else>—</template></el-descriptions-item>
            <el-descriptions-item label="Cellulare"><a v-if="s.contatto.cellulare" :href="`tel:${s.contatto.cellulare}`">{{ s.contatto.cellulare }}</a><template v-else>—</template></el-descriptions-item>
            <el-descriptions-item label="Telefono"><a v-if="s.contatto.telefono" :href="`tel:${s.contatto.telefono}`">{{ s.contatto.telefono }}</a><template v-else>—</template></el-descriptions-item>
            <el-descriptions-item label="Indirizzo" :span="2">{{ val(indirizzo) }}</el-descriptions-item>
          </el-descriptions>
        </el-card>

        <el-card shadow="never">
          <template #header>Area personale</template>
          <el-empty v-if="!s.areaPersonale.disponibile" description="Informazioni non disponibili." :image-size="60" />
          <el-empty v-else-if="!s.areaPersonale.presente" description="Nessun accesso all'area personale." :image-size="60" />
          <el-descriptions v-else :column="1" border>
            <el-descriptions-item label="Username">{{ val(s.areaPersonale.username) }}</el-descriptions-item>
            <el-descriptions-item label="Stato">
              <el-tag :type="s.areaPersonale.attivo ? 'success' : 'info'">{{ s.areaPersonale.attivo ? 'Attivo' : 'Non attivo' }}</el-tag>
            </el-descriptions-item>
            <el-descriptions-item label="Creato il">{{ s.areaPersonale.dataCreazione ? data(s.areaPersonale.dataCreazione) : '—' }}</el-descriptions-item>
          </el-descriptions>
        </el-card>
      </div>

      <el-card shadow="never" class="richieste">
        <template #header>Richieste ({{ s.richieste.length }})</template>
        <el-table
          :data="s.richieste" row-key="id" highlight-current-row empty-text="Nessuna richiesta."
          @row-click="(r: SchedaCliente['richieste'][number]) => router.push({ name: 'richiesta', params: { id: r.id } })"
        >
          <el-table-column prop="ticket" label="Numero" />
          <el-table-column label="Titolo"><template #default="{ row }">{{ val(row.titolo) }}</template></el-table-column>
          <el-table-column prop="stato" label="Stato" />
          <el-table-column label="Contratto"><template #default="{ row }">{{ etichetta(row.contratto) }}</template></el-table-column>
          <el-table-column label="Pagamento"><template #default="{ row }">{{ etichetta(row.pagamento) }}</template></el-table-column>
          <el-table-column label="Creata il"><template #default="{ row }">{{ data(row.creatoIl) }}</template></el-table-column>
        </el-table>
      </el-card>
    </template>
  </div>
</template>

<style scoped>
.pagina { max-width: 1400px; min-height: 200px; }
.testata { display: flex; justify-content: space-between; align-items: center; gap: 16px; flex-wrap: wrap; }
.tag { vertical-align: middle; margin-left: 6px; }
.errore { margin: 12px 0; }
.griglia { display: grid; grid-template-columns: minmax(0, 3fr) minmax(0, 2fr); gap: 16px; align-items: start; }
@media (max-width: 1100px) { .griglia { grid-template-columns: minmax(0, 1fr); } }
.campi { display: grid; grid-template-columns: repeat(auto-fill, minmax(14rem, 1fr)); column-gap: 16px; }
.azioni { display: flex; justify-content: flex-end; gap: 8px; }
.richieste { margin-top: 16px; }
.richieste :deep(.el-table__row) { cursor: pointer; }
</style>
