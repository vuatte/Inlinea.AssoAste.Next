<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { api, etichetta, type Elenco, type RichiestaRiga, type Stato } from '../api'
import { useAuth } from '../stores/auth'

const router = useRouter()
const auth = useAuth()
const righe = ref<RichiestaRiga[]>([])
const totale = ref(0)
const caricamento = ref(false)
const errore = ref('')
const stati = ref<Stato[]>([])
const statoId = ref<number | null>(null)
const q = ref('')
const pagina = ref(1)
const perPagina = ref(25)
let timer: ReturnType<typeof setTimeout> | undefined

async function carica() {
  caricamento.value = true
  errore.value = ''
  try {
    const p = new URLSearchParams({ page: String(pagina.value), pageSize: String(perPagina.value) })
    if (statoId.value != null) p.set('statoId', String(statoId.value)) // != : il menu svuotato può dare undefined oltre che null
    if (q.value.trim()) p.set('q', q.value.trim())
    const r = await api<Elenco>(`/incidenti?${p}`)
    righe.value = r.items
    totale.value = r.total
  } catch (e) {
    errore.value = e instanceof Error ? e.message : 'Errore di caricamento.'
  } finally {
    caricamento.value = false
  }
}

function filtra() {
  pagina.value = 1
  clearTimeout(timer)
  timer = setTimeout(carica, 300) // evita una chiamata per ogni tasto
}

onMounted(async () => {
  try { stati.value = await api<Stato[]>('/incidenti/stati') } catch { /* l'errore compare al caricamento dell'elenco */ }
  carica()
})

const data = (s: string) => new Date(s).toLocaleDateString('it-IT')
</script>

<template>
  <h1>Richieste</h1>
  <div class="filtri">
    <el-input v-model="q" placeholder="Cerca per numero, titolo, cliente, e-mail" clearable style="width: 22rem" @input="filtra" />
    <el-select v-model="statoId" placeholder="Tutti gli stati" clearable :value-on-clear="null" style="width: 14rem" @change="filtra">
      <el-option v-for="s in stati" :key="s.id" :label="s.nome" :value="s.id" />
    </el-select>
  </div>
  <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="errore" />
  <el-table
    v-loading="caricamento" :data="righe" row-key="id" highlight-current-row empty-text="Nessuna richiesta trovata."
    @row-click="(r: RichiestaRiga) => router.push({ name: 'richiesta', params: { id: r.id } })"
  >
    <el-table-column prop="ticket" label="Numero" />
    <el-table-column label="Cliente">
      <template #default="{ row }">
        <el-link v-if="auth.can('clienti.visualizza')" type="primary" @click.stop="router.push({ name: 'cliente', params: { id: row.contattoId } })">{{ row.contatto }}</el-link>
        <template v-else>{{ row.contatto }}</template>
      </template>
    </el-table-column>
    <el-table-column prop="titolo" label="Titolo" />
    <el-table-column prop="stato" label="Stato" />
    <el-table-column label="Contratto"><template #default="{ row }">{{ etichetta(row.contratto) }}</template></el-table-column>
    <el-table-column label="Pagamento"><template #default="{ row }">{{ etichetta(row.pagamento) }}</template></el-table-column>
    <el-table-column label="Creata il"><template #default="{ row }">{{ data(row.creatoIl) }}</template></el-table-column>
  </el-table>
  <el-pagination
    v-model:current-page="pagina" v-model:page-size="perPagina" class="paginazione" background
    layout="total, sizes, prev, pager, next" :total="totale" :page-sizes="[25, 50, 100]"
    @current-change="carica" @size-change="filtra"
  />
</template>

<style scoped>
.filtri { display: flex; gap: 0.75rem; margin-bottom: 1rem; flex-wrap: wrap; }
.errore { margin-bottom: 1rem; }
.paginazione { margin-top: 1rem; justify-content: flex-end; }
</style>
