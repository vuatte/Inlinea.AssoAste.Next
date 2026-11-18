<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { Delete, Plus } from '@element-plus/icons-vue'
import { api, type Prodotto, type ProdottoInput } from '../../api'

const prodotti = ref<Prodotto[]>([])
const caricamento = ref(false)
const errore = ref('')
const cerca = ref('')
const soloAttivi = ref(true)

async function carica() {
  caricamento.value = true
  errore.value = ''
  try { prodotti.value = await api<Prodotto[]>('/api/prodotti') }
  catch (e) { errore.value = e instanceof Error ? e.message : 'Errore di caricamento.' }
  finally { caricamento.value = false }
}
onMounted(carica)

// Valori dell'option set CRM var_tipopacchetto; null = nessuna famiglia (es. bollo).
const tipi = [{ valore: 806350000, nome: 'Acquirenti' }, { valore: 806350001, nome: 'Venditori' }]
const nomeTipo = (v: number | null) => tipi.find(t => t.valore === v)?.nome ?? '—'
const euro = (n: number) => n.toLocaleString('it-IT', { style: 'currency', currency: 'EUR' })

const visibili = computed(() => {
  const q = cerca.value.trim().toLowerCase()
  return prodotti.value.filter(p => (!soloAttivi.value || p.attivo) && (!q || p.nome.toLowerCase().includes(q)))
})

// Bundle: valore dei componenti a prezzo pieno, confrontato con il prezzo del bundle.
const perId = computed(() => new Map(prodotti.value.map(p => [p.id, p])))
const valoreComponenti = (c: { prodottoId: string; quantita: number }[]) =>
  c.reduce((s, x) => s + (perId.value.get(x.prodottoId)?.prezzo ?? 0) * x.quantita, 0)
const descriviComponenti = (p: Prodotto) =>
  p.componenti.map(c => `${c.quantita > 1 ? `${c.quantita} × ` : ''}${perId.value.get(c.prodottoId)?.nome ?? '?'}`).join(' + ')
// Un solo livello (regola del Backend): un componente non può diventare bundle e un bundle non può essere componente.
const componentiUsati = computed(() => new Set(prodotti.value.flatMap(p => p.componenti.map(c => c.prodottoId))))

const dlg = ref(false)
const idSel = ref<string | null>(null) // null = nuovo prodotto
const daCrm = ref(false)
const vuoto = (): ProdottoInput => ({ nome: '', tipoPacchetto: null, prezzo: 0, aliquotaIva: 22, attivo: true, componenti: [], richiedeBollo: false, bolloDigitale: false })
const form = ref<ProdottoInput>(vuoto())
const erroreDlg = ref('')
const salvando = ref(false)

const eComponente = computed(() => !!idSel.value && componentiUsati.value.has(idSel.value))
const scelgibili = computed(() => prodotti.value.filter(p => p.id !== idSel.value && !p.componenti.length))
const valoreForm = computed(() => valoreComponenti(form.value.componenti))
const risparmio = computed(() => valoreForm.value - form.value.prezzo)
const aggiungiComponente = () => form.value.componenti.push({ prodottoId: '', quantita: 1 })

function apri(p: Prodotto | null) {
  idSel.value = p?.id ?? null
  daCrm.value = !!p?.daCrm
  form.value = p
    ? { nome: p.nome, tipoPacchetto: p.tipoPacchetto, prezzo: p.prezzo, aliquotaIva: p.aliquotaIva, attivo: p.attivo, componenti: p.componenti.map(c => ({ ...c })), richiedeBollo: p.richiedeBollo, bolloDigitale: p.bolloDigitale }
    : vuoto()
  erroreDlg.value = ''
  dlg.value = true
}

async function salva() {
  if (salvando.value) return
  if (!form.value.nome.trim()) { erroreDlg.value = 'Il nome è obbligatorio.'; return }
  if (form.value.componenti.some(c => !c.prodottoId)) { erroreDlg.value = 'Scegli il prodotto di ogni componente, o togli le righe vuote.'; return }
  salvando.value = true
  erroreDlg.value = ''
  try {
    const body = JSON.stringify({ ...form.value, nome: form.value.nome.trim() })
    await api(idSel.value ? `/api/prodotti/${idSel.value}` : '/api/prodotti', { method: idSel.value ? 'PUT' : 'POST', body })
    dlg.value = false
    await carica()
  } catch (e) {
    erroreDlg.value = e instanceof Error ? e.message : 'Errore di salvataggio.'
  } finally {
    salvando.value = false
  }
}
</script>

<template>
  <div class="testata-pagina">
    <h1>Prodotti</h1>
    <el-button type="primary" :icon="Plus" :disabled="caricamento" @click="apri(null)">Nuovo prodotto</el-button>
  </div>
  <p class="sotto">Catalogo dei prodotti acquistabili. I prodotti non si eliminano perché restano nelle richieste già fatte: si disattivano.</p>

  <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="spazio" />

  <el-card shadow="never">
    <div class="filtri">
      <el-input v-model="cerca" placeholder="Cerca per nome" clearable style="width: 18rem" />
      <el-checkbox v-model="soloAttivi">Solo attivi</el-checkbox>
    </div>
    <el-table v-loading="caricamento" :data="visibili" row-key="id" empty-text="Nessun prodotto." row-class-name="cliccabile" @row-click="apri">
      <el-table-column label="Nome" min-width="260">
        <template #default="{ row }">
          {{ row.nome }} <el-tag v-if="row.componenti.length" size="small" type="warning" effect="plain">Bundle</el-tag>
          <div v-if="row.componenti.length" class="nota">{{ descriviComponenti(row) }}</div>
        </template>
      </el-table-column>
      <el-table-column label="Tipo" width="130"><template #default="{ row }">{{ nomeTipo(row.tipoPacchetto) }}</template></el-table-column>
      <el-table-column label="Prezzo" width="150" align="right">
        <template #default="{ row }">
          {{ euro(row.prezzo) }}
          <div v-if="row.componenti.length && valoreComponenti(row.componenti) > row.prezzo" class="nota">invece di <s>{{ euro(valoreComponenti(row.componenti)) }}</s></div>
        </template>
      </el-table-column>
      <el-table-column label="IVA" width="80" align="right"><template #default="{ row }">{{ row.aliquotaIva }}%</template></el-table-column>
      <el-table-column label="Stato" width="110">
        <template #default="{ row }"><el-tag :type="row.attivo ? 'success' : 'info'" size="small">{{ row.attivo ? 'Attivo' : 'Disattivo' }}</el-tag></template>
      </el-table-column>
      <el-table-column width="110" align="right">
        <template #default="{ row }"><el-button size="small" @click.stop="apri(row)">Modifica</el-button></template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dlg" :title="idSel ? 'Modifica prodotto' : 'Nuovo prodotto'" width="40rem">
    <el-alert v-if="daCrm" title="Prodotto importato dal CRM: un nuovo import sovrascrive le modifiche fatte qui." type="info" show-icon :closable="false" class="spazio" />
    <el-alert v-if="erroreDlg" :title="erroreDlg" type="error" show-icon :closable="false" class="spazio" />
    <el-form label-position="top" @submit.prevent="salva">
      <el-form-item label="Nome" required><el-input v-model="form.nome" maxlength="200" /></el-form-item>
      <el-form-item label="Tipo pacchetto">
        <el-select v-model="form.tipoPacchetto" placeholder="Nessuno" clearable :value-on-clear="null" class="pieno">
          <el-option v-for="t in tipi" :key="t.valore" :label="t.nome" :value="t.valore" />
        </el-select>
      </el-form-item>
      <div class="colonne">
        <el-form-item label="Prezzo (€, IVA esclusa)" required>
          <el-input-number v-model="form.prezzo" :min="0" :precision="2" :step="10" controls-position="right" class="pieno" />
        </el-form-item>
        <el-form-item label="Aliquota IVA (%)" required>
          <el-input-number v-model="form.aliquotaIva" :min="0" :max="100" :precision="2" controls-position="right" class="pieno" />
        </el-form-item>
      </div>
      <el-form-item><el-switch v-model="form.attivo" active-text="Attivo" inactive-text="Disattivo" /></el-form-item>
      <el-form-item>
        <el-checkbox v-model="form.richiedeBollo">Aggiunge il Bollo Digitale</el-checkbox>
        <el-checkbox v-model="form.bolloDigitale">È il Bollo Digitale</el-checkbox>
      </el-form-item>

      <el-form-item label="Componenti del bundle">
        <div class="pieno">
          <p v-if="eComponente" class="nota">Questo prodotto è componente di un bundle: non può essere a sua volta un bundle.</p>
          <template v-else>
            <p v-if="!form.componenti.length" class="nota">Nessun componente: è un prodotto singolo. Aggiungi dei componenti per farne un bundle.</p>
            <div v-for="(c, i) in form.componenti" :key="i" class="componente">
              <el-select v-model="c.prodottoId" filterable placeholder="Prodotto" class="cresce">
                <el-option
                  v-for="p in scelgibili" :key="p.id" :label="`${p.nome} (${euro(p.prezzo)})`" :value="p.id"
                  :disabled="p.id !== c.prodottoId && form.componenti.some(x => x.prodottoId === p.id)"
                />
              </el-select>
              <el-input-number v-model="c.quantita" :min="1" :step="1" step-strictly controls-position="right" class="quantita" aria-label="Quantità" />
              <el-button :icon="Delete" text aria-label="Togli componente" @click="form.componenti.splice(i, 1)" />
            </div>
            <el-button size="small" :icon="Plus" @click="aggiungiComponente">Aggiungi componente</el-button>
            <div v-if="form.componenti.length" class="riepilogo">
              Componenti a prezzo pieno: <strong>{{ euro(valoreForm) }}</strong> · prezzo bundle: <strong>{{ euro(form.prezzo) }}</strong>
              <el-tag v-if="risparmio > 0" type="success" size="small">risparmio {{ euro(risparmio) }} ({{ Math.round(risparmio / valoreForm * 100) }}%)</el-tag>
              <el-tag v-else-if="risparmio < 0" type="danger" size="small">costa {{ euro(-risparmio) }} più dei componenti</el-tag>
            </div>
          </template>
        </div>
      </el-form-item>
    </el-form>
    <template #footer>
      <el-button :disabled="salvando" @click="dlg = false">Annulla</el-button>
      <el-button type="primary" :loading="salvando" @click="salva">Salva</el-button>
    </template>
  </el-dialog>
</template>

<style scoped>
.testata-pagina { display: flex; align-items: center; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
.sotto { color: var(--el-text-color-secondary); margin-top: 0; }
.spazio { margin-bottom: 1rem; }
.filtri { display: flex; align-items: center; gap: 1rem; margin-bottom: 1rem; flex-wrap: wrap; }
.colonne { display: grid; grid-template-columns: 1fr 1fr; gap: 0 1rem; }
.pieno { width: 100%; }
:deep(.cliccabile) { cursor: pointer; }
.nota { color: var(--el-text-color-secondary); font-size: 12px; margin: 0; }
.componente { display: flex; gap: 8px; align-items: center; margin-bottom: 8px; }
.cresce { flex: 1; min-width: 0; }
.quantita { width: 110px; }
.riepilogo { margin-top: 10px; display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
</style>
