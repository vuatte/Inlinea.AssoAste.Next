<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { List, Search, User, VideoPlay } from '@element-plus/icons-vue'
import {
  api, ApiError, type Annuncio, type ElencoUtentiRicerche, type RicercaSalvata, type SchedaUtente, type Simulazione, type UtenteRicerche,
} from '../../api'
import { useAuth } from '../../stores/auth'

const auth = useAuth()

// shortcut: tipologie fisse (idCategoriaBene di Scripts/preferenze.js), nessun endpoint di elenco; aggiornare a mano se cambiano.
const opzTipologie = [
  { id: 18, nome: 'Appartamento' }, { id: 114, nome: 'Villa' }, { id: 92, nome: 'Negozio' }, { id: 112, nome: 'Ufficio' },
  { id: 82, nome: 'Magazzino' }, { id: 56, nome: 'Garage o autorimessa' }, { id: 100, nome: 'Posto auto' }, { id: 108, nome: 'Terreno' },
]
const nomeTipologia = (id: number) => opzTipologie.find(t => t.id === id)?.nome ?? String(id)

const MAX = 500000
// shortcut: il Backend accetta UN comune (uguaglianza esatta) e UNA tipologia: niente selezione multipla, comune in campo libero.
const q = ref('')
const comune = ref('')
const tipologia = ref<number | null>(null)
const prezzo = ref<[number, number]>([0, MAX])
const prezzoAttivo = computed(() => prezzo.value[0] > 0 || prezzo.value[1] < MAX)
const filtriAttivi = computed(() => !!(q.value.trim() || comune.value.trim() || tipologia.value != null || prezzoAttivo.value))

const righe = ref<UtenteRicerche[]>([])
const totale = ref(0)
const caricamento = ref(false)
const errore = ref('')
const pagina = ref(1)
const perPagina = ref(25)
const sort = ref('') // vuoto = predefinito del Backend (-ultimaVisualizzazione)
let timer: ReturnType<typeof setTimeout> | undefined
let seq = 0
let inAttesa = false // debounce in corso
let paginaRichiesta = 1

async function carica() {
  const mio = ++seq
  paginaRichiesta = pagina.value
  caricamento.value = true
  errore.value = ''
  try {
    const p = new URLSearchParams({ page: String(pagina.value), pageSize: String(perPagina.value) })
    if (q.value.trim()) p.set('q', q.value.trim())
    if (comune.value.trim()) p.set('comune', comune.value.trim())
    if (tipologia.value != null) p.set('tipologia', String(tipologia.value)) // != : il menu svuotato può dare undefined oltre che null
    if (prezzo.value[0] > 0) p.set('prezzoMin', String(prezzo.value[0]))
    if (prezzo.value[1] < MAX) p.set('prezzoMax', String(prezzo.value[1]))
    if (sort.value) p.set('sort', sort.value)
    const r = await api<ElencoUtentiRicerche>(`/api/ricerche-salvate/utenti?${p}`)
    if (mio !== seq) return // risposta superata da una richiesta più recente
    righe.value = r.items
    totale.value = r.total
  } catch (e) {
    if (mio !== seq) return
    errore.value = e instanceof Error ? e.message : 'Errore di caricamento.'
  } finally {
    if (mio === seq) caricamento.value = false
  }
}

function filtra(ritardo = 0) {
  pagina.value = 1
  clearTimeout(timer)
  inAttesa = ritardo > 0
  if (ritardo) timer = setTimeout(() => { inAttesa = false; carica() }, ritardo) // evita una chiamata per ogni tasto
  else carica()
}

// current-change scatta anche per il reset programmatico a pagina 1 fatto da filtra(): lì la richiesta c'è già (o è in debounce)
function cambiaPagina() { if (!inAttesa && pagina.value !== paginaRichiesta) carica() }

function azzera() { q.value = ''; comune.value = ''; tipologia.value = null; prezzo.value = [0, MAX]; filtra() }
function cancella(f: () => void) { f(); filtra() }

function ordina({ prop, order }: { prop: string; order: 'ascending' | 'descending' | null }) {
  sort.value = order ? (order === 'descending' ? '-' : '') + prop : ''
  filtra()
}

onMounted(carica)
onBeforeUnmount(() => { clearTimeout(timer); seq++; seqScheda++; seqSim++ })

const data = (s: string | null) => (s ? new Date(s).toLocaleDateString('it-IT') : '—')
const euro = (n: number | null) => (n === null || n === undefined ? '—' : n.toLocaleString('it-IT', { style: 'currency', currency: 'EUR' }))
const val = (s: string | null | undefined) => (s ? s : '—')

// --- scheda utente (drawer) ---
const aperto = ref(false)
const utenteSel = ref<UtenteRicerche | null>(null)
const scheda = ref<SchedaUtente | null>(null)
const tab = ref('anagrafica')
const caricaScheda = ref(false)
const erroreScheda = ref('')
let seqScheda = 0

async function apri(u: UtenteRicerche, scheda_ = 'anagrafica') {
  const mio = ++seqScheda
  utenteSel.value = u
  scheda.value = null
  tab.value = scheda_
  erroreScheda.value = ''
  aperto.value = true
  caricaScheda.value = true
  try {
    const s = await api<SchedaUtente>(`/api/ricerche-salvate/utenti/${u.idAnagrafica}`)
    if (mio === seqScheda) scheda.value = s
  } catch (e) {
    if (mio === seqScheda) erroreScheda.value = e instanceof Error ? e.message : 'Errore di caricamento.'
  } finally {
    if (mio === seqScheda) caricaScheda.value = false
  }
}

// --- simulazione ---
const simAperta = ref(false)
const simRicerca = ref<RicercaSalvata | null>(null)
const simRisultato = ref<Simulazione | null>(null)
const simCaricamento = ref(false)
const simErrore = ref('')
let seqSim = 0

const puoSimulare = computed(() => auth.can('ricerche.simula'))
function motivoNoSimula(r: RicercaSalvata) {
  if (!puoSimulare.value) return 'Non hai il permesso di simulare le ricerche.'
  if (r.parametri === null) return 'Parametri non leggibili: la ricerca non è simulabile.'
  return ''
}

async function simula(r: RicercaSalvata) {
  const mio = ++seqSim
  simRicerca.value = r
  simRisultato.value = null
  simErrore.value = ''
  simAperta.value = true
  simCaricamento.value = true
  try {
    const s = await api<Simulazione>(`/api/ricerche-salvate/${r.id}/simula`, { method: 'POST' })
    if (mio === seqSim) simRisultato.value = s
  } catch (e) {
    // 404 / 422 / 502: il Backend restituisce un messaggio già in italiano (api() lo espone in e.message)
    if (mio === seqSim) simErrore.value = e instanceof ApiError || e instanceof Error ? e.message : 'Errore di simulazione.'
  } finally {
    if (mio === seqSim) simCaricamento.value = false
  }
}

const lottoDi = (a: Annuncio) => a.lotto || ([a.tribunale, a.numeroProcedura && a.annoProcedura ? `${a.numeroProcedura}/${a.annoProcedura}` : null].filter(Boolean).join(' · ') || '—')
</script>

<template>
  <h1>Utenti con ricerche salvate</h1>

  <el-card shadow="never" class="filtri">
    <div class="riga">
      <el-input v-model="q" :prefix-icon="Search" placeholder="Cerca utente: nome, cognome, email, telefono" clearable class="cerca" @input="filtra(300)" @clear="filtra()" />
      <el-input v-model="comune" placeholder="Comune (nome esatto)" clearable style="width: 13rem" @input="filtra(300)" @clear="filtra()" />
      <el-select v-model="tipologia" placeholder="Tipologia" clearable :value-on-clear="null" style="width: 13rem" @change="filtra()">
        <el-option v-for="t in opzTipologie" :key="t.id" :label="t.nome" :value="t.id" />
      </el-select>
      <div class="prezzo">
        <div class="prezzo-label">Prezzo: {{ euro(prezzo[0]) }} – {{ euro(prezzo[1]) }}</div>
        <el-slider v-model="prezzo" range :min="0" :max="MAX" :step="10000" :show-tooltip="false" @change="filtra()" />
      </div>
      <el-button text @click="azzera">Azzera</el-button>
    </div>
    <div v-if="filtriAttivi" class="chips">
      <el-tag v-if="q.trim()" closable @close="cancella(() => (q = ''))">Utente: {{ q }}</el-tag>
      <el-tag v-if="comune.trim()" closable @close="cancella(() => (comune = ''))">Comune: {{ comune }}</el-tag>
      <el-tag v-if="tipologia != null" closable @close="cancella(() => (tipologia = null))">Tipologia: {{ nomeTipologia(tipologia) }}</el-tag>
      <el-tag v-if="prezzoAttivo" closable @close="cancella(() => (prezzo = [0, MAX]))">Prezzo: {{ euro(prezzo[0]) }} – {{ euro(prezzo[1]) }}</el-tag>
    </div>
  </el-card>

  <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="errore" />
  <el-card shadow="never">
    <template #header><strong>{{ totale }} utenti</strong></template>
    <el-table
      v-loading="caricamento" :data="righe" row-key="idAnagrafica" empty-text="Nessun utente corrisponde ai filtri."
      :default-sort="{ prop: 'ultimaVisualizzazione', order: 'descending' }" @sort-change="ordina" @row-click="(r: UtenteRicerche) => apri(r)"
    >
      <el-table-column prop="cognome" label="Cognome" sortable="custom" min-width="130" />
      <el-table-column label="Nome"><template #default="{ row }">{{ val(row.nome) }}</template></el-table-column>
      <el-table-column label="Email" min-width="190">
        <template #default="{ row }"><a :href="`mailto:${encodeURIComponent(row.email)}`" @click.stop>{{ row.email }}</a></template>
      </el-table-column>
      <el-table-column label="Telefono">
        <template #default="{ row }"><a v-if="row.telefono" :href="`tel:${row.telefono}`" @click.stop>{{ row.telefono }}</a><template v-else>—</template></template>
      </el-table-column>
      <!-- il conteggio ignora i filtri attivi (comportamento del Backend) -->
      <el-table-column prop="numeroRicerche" label="Ricerche totali" sortable="custom" width="150">
        <template #default="{ row }"><el-tag type="info" round>{{ row.numeroRicerche }}</el-tag></template>
      </el-table-column>
      <el-table-column prop="ultimaVisualizzazione" label="Ultima visualizzazione" sortable="custom" width="200">
        <template #default="{ row }">{{ data(row.ultimaVisualizzazione) }}</template>
      </el-table-column>
      <el-table-column width="100" align="right" fixed="right">
        <template #default="{ row }">
          <el-tooltip content="Scheda cliente" placement="top">
            <el-button size="small" circle :icon="User" aria-label="Scheda cliente" @click.stop="apri(row, 'anagrafica')" />
          </el-tooltip>
          <el-tooltip content="Ricerche salvate" placement="top">
            <el-button size="small" circle :icon="List" aria-label="Ricerche salvate" @click.stop="apri(row, 'ricerche')" />
          </el-tooltip>
        </template>
      </el-table-column>
    </el-table>
    <el-pagination
      v-model:current-page="pagina" v-model:page-size="perPagina" class="paginazione" background
      layout="total, sizes, prev, pager, next" :total="totale" :page-sizes="[25, 50, 100]"
      @current-change="cambiaPagina" @size-change="filtra()"
    />
  </el-card>

  <el-drawer v-model="aperto" :title="utenteSel ? `${utenteSel.nome ?? ''} ${utenteSel.cognome}`.trim() : ''" size="40rem">
    <div v-loading="caricaScheda" class="scheda">
      <el-alert v-if="erroreScheda" :title="erroreScheda" type="error" show-icon :closable="false" />
      <el-tabs v-if="scheda" v-model="tab">
        <el-tab-pane label="Anagrafica" name="anagrafica">
          <el-descriptions :column="1" border>
            <el-descriptions-item label="Nome">{{ val(scheda.nome) }}</el-descriptions-item>
            <el-descriptions-item label="Cognome">{{ val(scheda.cognome) }}</el-descriptions-item>
            <el-descriptions-item label="Email"><a v-if="scheda.email" :href="`mailto:${encodeURIComponent(scheda.email)}`">{{ scheda.email }}</a><template v-else>—</template></el-descriptions-item>
            <el-descriptions-item label="Telefono"><a v-if="scheda.telefono" :href="`tel:${scheda.telefono}`">{{ scheda.telefono }}</a><template v-else>—</template></el-descriptions-item>
            <el-descriptions-item label="Codice fiscale">{{ val(scheda.codiceFiscale) }}</el-descriptions-item>
            <el-descriptions-item label="Username">{{ val(scheda.username) }}</el-descriptions-item>
            <el-descriptions-item label="Attivo">{{ scheda.attivo ? 'Sì' : 'No' }}</el-descriptions-item>
            <el-descriptions-item label="Data creazione">{{ data(scheda.dataCreazione) }}</el-descriptions-item>
          </el-descriptions>
        </el-tab-pane>
        <el-tab-pane :label="`Ricerche salvate (${scheda.ricerche.length})`" name="ricerche">
          <el-empty v-if="!scheda.ricerche.length" description="Nessuna ricerca salvata." />
          <el-collapse v-else accordion>
            <el-collapse-item v-for="r in scheda.ricerche" :key="r.id" :title="r.descrizione || `Ricerca #${r.id}`" :name="r.id">
              <el-descriptions :column="1" border size="small">
                <el-descriptions-item label="Data inserimento">{{ data(r.dataInserimento) }}</el-descriptions-item>
                <el-descriptions-item label="Ultima visualizzazione">{{ data(r.ultimaVisualizzazione) }}</el-descriptions-item>
                <el-descriptions-item label="Notifiche e-mail">{{ r.notificheMail ? 'Attive' : 'Non attive' }}</el-descriptions-item>
                <template v-if="r.parametri">
                  <el-descriptions-item v-for="(p, i) in r.parametri" :key="i" :label="p.etichetta">{{ p.valore }}</el-descriptions-item>
                </template>
              </el-descriptions>
              <el-alert v-if="r.parametri === null" title="Parametri non leggibili" type="warning" show-icon :closable="false" class="sim" />
              <el-tooltip :disabled="!motivoNoSimula(r)" :content="motivoNoSimula(r)" placement="top">
                <span class="sim-wrap">
                  <el-button type="primary" size="small" :icon="VideoPlay" :disabled="!!motivoNoSimula(r)" @click="simula(r)">Simula ricerca</el-button>
                </span>
              </el-tooltip>
            </el-collapse-item>
          </el-collapse>
        </el-tab-pane>
      </el-tabs>
    </div>
  </el-drawer>

  <el-dialog v-model="simAperta" :title="`Simulazione: ${simRicerca?.descrizione ?? ''}`" width="56rem">
    <div v-loading="simCaricamento" class="sim-corpo">
      <el-alert v-if="simErrore" :title="simErrore" type="error" show-icon :closable="false" />
      <template v-if="simRisultato">
        <p><strong>{{ simRisultato.total }}</strong> annunci trovati<span v-if="simRisultato.total > simRisultato.rows.length"> (mostrati i primi {{ simRisultato.rows.length }})</span>.</p>
        <el-table :data="simRisultato.rows" size="small" empty-text="Nessun annuncio." max-height="420">
          <el-table-column label="Lotto" min-width="190"><template #default="{ row }">{{ lottoDi(row) }}</template></el-table-column>
          <el-table-column label="Tipologia"><template #default="{ row }">{{ val(row.tipologiaBene) }}</template></el-table-column>
          <el-table-column label="Comune"><template #default="{ row }">{{ val(row.comune) }}</template></el-table-column>
          <el-table-column label="Prezzo base" align="right"><template #default="{ row }">{{ euro(row.prezzoBase) }}</template></el-table-column>
          <el-table-column label="Data vendita"><template #default="{ row }">{{ data(row.dataVendita) }}</template></el-table-column>
        </el-table>
      </template>
    </div>
    <template #footer>
      <el-button v-if="simRicerca" :disabled="simCaricamento" @click="simula(simRicerca)">Rilancia</el-button>
      <el-button type="primary" @click="simAperta = false">Chiudi</el-button>
    </template>
  </el-dialog>
</template>

<style scoped>
.filtri { margin-bottom: 1rem; }
.riga { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: flex-end; }
.cerca { flex: 1 1 18rem; }
.prezzo { width: 15rem; padding: 0 0.5rem; }
.prezzo-label { font-size: 0.85rem; color: var(--el-text-color-regular); }
.chips { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-top: 0.75rem; }
.errore { margin-bottom: 1rem; }
.paginazione { margin-top: 1rem; justify-content: flex-end; }
.scheda { min-height: 6rem; }
.sim { margin-top: 0.75rem; }
.sim-wrap { display: inline-block; margin-top: 0.75rem; }
.sim-corpo { min-height: 5rem; }
</style>
