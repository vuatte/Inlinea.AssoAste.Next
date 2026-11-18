<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { elencoModelli, type AreaEmail, type ModelloEmailRiga } from '../../modelliEmail'

const router = useRouter()
const modelli = ref<ModelloEmailRiga[]>([])
const caricamento = ref(false)
const errore = ref('')

async function carica() {
  caricamento.value = true
  errore.value = ''
  try { modelli.value = await elencoModelli() }
  catch (e) { errore.value = e instanceof Error ? e.message : 'Errore di caricamento.' }
  finally { caricamento.value = false }
}
onMounted(carica)

const aree: { area: AreaEmail; titolo: string }[] = [
  { area: 'Richieste', titolo: 'Gestione richieste' },
  { area: 'Firma', titolo: 'Firma e riconoscimento' },
  { area: 'Sito', titolo: 'Sito (attive quando il sito userà il nuovo Backend)' },
]
const gruppi = computed(() => aree.map(a => ({ ...a, righe: modelli.value.filter(m => m.area === a.area) })).filter(g => g.righe.length))
const data = (d: string | null) => d ? new Date(d).toLocaleString('it-IT', { dateStyle: 'short', timeStyle: 'short' }) : ''
const apri = (m: ModelloEmailRiga) => router.push({ name: 'modello-email', params: { codice: m.codice } })
</script>

<template>
  <div class="pagina">
    <h1>Modelli email</h1>
    <p class="sotto">Testi, destinatari e allegati delle email inviate dal sistema. Clicca un modello per modificarlo.</p>
    <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false">
      <el-button size="small" @click="carica">Riprova</el-button>
    </el-alert>
    <div v-loading="caricamento">
      <section v-for="g in gruppi" :key="g.area" class="gruppo">
        <h2>{{ g.titolo }}</h2>
        <el-table :data="g.righe" row-class-name="cliccabile" @row-click="apri">
          <el-table-column label="Modello" min-width="220">
            <template #default="{ row }">
              <div class="nome">{{ row.nome }}</div>
              <div class="descr">{{ row.descrizione }}</div>
            </template>
          </el-table-column>
          <el-table-column label="Stato" width="190">
            <template #default="{ row }">
              <el-tag v-if="!row.attivo" type="info" size="small">Disattivato</el-tag>
              <el-tag v-if="row.modificato" type="warning" size="small">Modificato</el-tag>
              <el-tag v-if="row.attivo && !row.modificato" type="success" size="small">Originale</el-tag>
            </template>
          </el-table-column>
          <el-table-column label="Ultima modifica" width="230">
            <template #default="{ row }">
              <span v-if="row.modificatoIl">{{ data(row.modificatoIl) }}<br><small>{{ row.modificatoDa }}</small></span>
            </template>
          </el-table-column>
        </el-table>
      </section>
    </div>
  </div>
</template>

<style scoped>
.pagina { padding: 20px; }
.sotto { color: var(--el-text-color-secondary); margin-top: -6px; }
.gruppo { margin-top: 20px; }
.gruppo h2 { font-size: 16px; margin: 0 0 8px; }
.nome { font-weight: 600; }
.descr { color: var(--el-text-color-secondary); font-size: 13px; }
:deep(.cliccabile) { cursor: pointer; }
.el-tag + .el-tag { margin-left: 4px; }
</style>
