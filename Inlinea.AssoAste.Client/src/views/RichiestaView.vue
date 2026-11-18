<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ArrowLeft } from '@element-plus/icons-vue'
import { api, etichetta, type Attivita, type Dettaglio, type Stato } from '../api'
import { useAuth } from '../stores/auth'

const props = defineProps<{ id: string }>()
const router = useRouter()
const auth = useAuth()
const caricamento = ref(true)
const d = ref<Dettaglio | null>(null)
const timeline = ref<Attivita[]>([])
const stati = ref<Stato[]>([])
const errore = ref('')
const nota = ref('')
const invio = ref(false)
const forzaAperta = ref(false)
const forzaStato = ref<number | null>(null)
const forzaMotivo = ref('')

// Etichette leggibili per gli eventi staff (i nomi tecnici sono quelli della tabella TransizioneStato).
const etichette: Record<string, string> = { LavorazioneIniziata: 'Inizia lavorazione', Completata: 'Segna come completata', Annullata: 'Annulla richiesta' }

async function carica() {
  errore.value = ''
  try {
    ;[d.value, timeline.value] = await Promise.all([
      api<Dettaglio>(`/incidenti/${props.id}`),
      api<Attivita[]>(`/incidenti/${props.id}/timeline`),
    ])
  } catch (e) { errore.value = messaggio(e) } finally { caricamento.value = false }
}

const messaggio = (e: unknown) => (e instanceof Error ? e.message : 'Operazione non riuscita.')

/** Esegue una scrittura, poi ricarica; gli errori (es. 409 transizione non ammessa) restano visibili sopra la scheda. */
async function esegui(path: string, body: unknown) {
  invio.value = true
  errore.value = ''
  try {
    await api(path, { method: 'POST', body: JSON.stringify(body) })
    await carica()
    return true
  } catch (e) { errore.value = messaggio(e); return false } finally { invio.value = false }
}

async function aggiungiNota() {
  if (nota.value.trim() && await esegui(`/incidenti/${props.id}/note`, { testo: nota.value })) nota.value = ''
}

const applica = (evento: string) => esegui(`/incidenti/${props.id}/stato`, { evento })

async function forza() {
  if (forzaStato.value === null || !forzaMotivo.value.trim()) return
  if (await esegui(`/incidenti/${props.id}/stato/forza`, { statoId: forzaStato.value, motivo: forzaMotivo.value })) {
    forzaAperta.value = false
    forzaMotivo.value = ''
    forzaStato.value = null
  }
}

async function apriForza() {
  if (!stati.value.length) stati.value = await api<Stato[]>('/incidenti/stati').catch(() => [])
  forzaAperta.value = true
}

const altriStati = computed(() => stati.value.filter(s => s.id !== d.value?.statoId))
const cliente = computed(() => d.value ? [d.value.contatto.cognome, d.value.contatto.nome, d.value.contatto.ragioneSociale].filter(Boolean).join(' ') : '')
const dataOra = (s: string) => new Date(s).toLocaleString('it-IT')
const val = (s: string | null | undefined) => s || '—'
// Colore in timeline per tipo di attività (TipoAttivita del Backend).
const coloreTipo: Record<string, 'primary' | 'success' | 'warning' | 'info'> = { Email: 'primary', Nota: 'warning', Telefonata: 'success', CambioStato: 'info', Sistema: 'info' }
const nomeTipo: Record<string, string> = { CambioStato: 'Cambio stato' }
/** Corpo email/attività come testo semplice: niente v-html (contenuto esterno), si estrae il testo mantenendo gli a capo. */
function testo(corpo: string) {
  if (!/<[a-z!/]/i.test(corpo)) return corpo.trim()
  const doc = new DOMParser().parseFromString(corpo.replace(/<br\s*\/?>|<\/(p|div|li|tr|h\d)>/gi, '$&\n'), 'text/html')
  doc.querySelectorAll('script, style, head').forEach(n => n.remove())
  return (doc.body.textContent ?? '').replace(/ /g, ' ').replace(/[ \t]+\n/g, '\n').replace(/\n{3,}/g, '\n\n').trim()
}
const BLOCCO = 20
const visibili = ref(BLOCCO)
const attivita = computed(() => timeline.value.slice(0, visibili.value).map(a => ({ ...a, testo: a.corpo ? testo(a.corpo) : '' })))
// Attività aperta nel drawer; il corpo HTML va in un iframe sandbox (niente script), il testo semplice resta testo.
const selezionata = ref<(Attivita & { testo: string }) | null>(null)
const drawerAperto = computed({ get: () => !!selezionata.value, set: v => { if (!v) selezionata.value = null } })
const eHtml = (corpo: string | null) => !!corpo && /<[a-z!/]/i.test(corpo)
// L'iframe non eredita gli stili dell'app: font di base dell'app (in testa, così gli stili dell'email prevalgono).
const conFontBase = (html: string) => `<style>body{margin:12px;font-family:system-ui,-apple-system,'Segoe UI',sans-serif;font-size:14px;line-height:1.5;color:#222}</style>${html}`
const euro = (n: number) => n.toLocaleString('it-IT', { style: 'currency', currency: 'EUR' })

onMounted(carica)
</script>

<template>
  <div v-loading="caricamento" class="pagina">
    <el-button text :icon="ArrowLeft" @click="router.push({ name: 'richieste' })">Richieste</el-button>
    <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="errore" />

    <template v-if="d">
      <div class="testata">
        <div>
          <h1>{{ d.ticket }} <el-tag size="large" effect="dark" class="stato">{{ d.stato }}</el-tag></h1>
          <p class="sotto">{{ d.titolo ?? 'Senza titolo' }} · creata il {{ dataOra(d.creatoIl) }}</p>
        </div>
        <div class="azioni">
          <el-button v-for="a in d.azioni" :key="a" type="primary" :disabled="invio" @click="applica(a)">{{ etichette[a] ?? a }}</el-button>
          <el-button :disabled="invio" @click="apriForza">Forza stato…</el-button>
        </div>
      </div>
      <p v-if="d.descrizione" class="descrizione">{{ d.descrizione }}</p>

      <div class="griglia">
        <div class="colonna">
          <el-card shadow="never">
            <template #header>Cliente</template>
            <el-descriptions :column="1" border>
              <el-descriptions-item label="Nominativo">
                <router-link v-if="auth.can('clienti.visualizza')" :to="{ name: 'cliente', params: { id: d.contatto.id } }">{{ val(cliente) }}</router-link>
                <template v-else>{{ val(cliente) }}</template>
              </el-descriptions-item>
              <el-descriptions-item label="Email"><a v-if="d.contatto.email" :href="`mailto:${d.contatto.email}`">{{ d.contatto.email }}</a><template v-else>—</template></el-descriptions-item>
              <el-descriptions-item label="PEC"><a v-if="d.contatto.pec" :href="`mailto:${d.contatto.pec}`">{{ d.contatto.pec }}</a><template v-else>—</template></el-descriptions-item>
              <el-descriptions-item label="Cellulare"><a v-if="d.contatto.cellulare" :href="`tel:${d.contatto.cellulare}`">{{ d.contatto.cellulare }}</a><template v-else>—</template></el-descriptions-item>
            </el-descriptions>
          </el-card>

          <el-card shadow="never">
            <template #header>Procedura</template>
            <el-descriptions :column="2" border>
              <el-descriptions-item label="Numero / anno">{{ val(d.numeroProcedura) }} / {{ val(d.annoProcedura) }}</el-descriptions-item>
              <el-descriptions-item label="Lotto">{{ val(d.lotto) }}</el-descriptions-item>
              <el-descriptions-item label="Id asta" :span="2">{{ val(d.idAsta) }}</el-descriptions-item>
            </el-descriptions>
          </el-card>

          <el-card shadow="never">
            <template #header>Contratto e pagamento</template>
            <el-descriptions :column="1" border>
              <el-descriptions-item label="Contratto">{{ etichetta(d.contratto) }}</el-descriptions-item>
              <el-descriptions-item label="Preferenza cliente">{{ etichetta(d.preferenzaPagamento) }}</el-descriptions-item>
              <el-descriptions-item label="Metodo">{{ etichetta(d.metodoPagamento) }}</el-descriptions-item>
              <el-descriptions-item label="Pagamento">{{ etichetta(d.pagamento) }}</el-descriptions-item>
              <el-descriptions-item label="Notifica post-firma">{{ val(d.notificaPostFirma) }}</el-descriptions-item>
            </el-descriptions>
          </el-card>

          <el-card shadow="never">
            <template #header>Prodotti</template>
            <el-table :data="d.righe" size="small" empty-text="Nessun prodotto.">
              <el-table-column prop="nome" label="Prodotto" min-width="180" />
              <el-table-column prop="quantita" label="Q.tà" width="70" align="right" />
              <el-table-column label="Prezzo" width="110" align="right"><template #default="{ row }">{{ euro(row.prezzo) }}</template></el-table-column>
              <el-table-column label="Sconto" width="90" align="right"><template #default="{ row }">{{ row.sconto ? row.sconto.toLocaleString('it-IT') : '—' }}</template></el-table-column>
              <el-table-column label="IVA" width="70" align="right"><template #default="{ row }">{{ row.aliquotaIva }}%</template></el-table-column>
            </el-table>
          </el-card>
        </div>

        <el-card shadow="never">
          <template #header>Timeline</template>
          <el-input v-model="nota" type="textarea" :autosize="{ minRows: 3 }" placeholder="Aggiungi una nota interna" class="pieno" />
          <div class="invia"><el-button type="primary" :disabled="invio || !nota.trim()" @click="aggiungiNota">Aggiungi nota</el-button></div>
          <el-timeline v-if="timeline.length">
            <el-timeline-item v-for="a in attivita" :key="a.id" :timestamp="dataOra(a.data)" placement="top" :type="coloreTipo[a.tipo]">
              <div
                class="evento" :class="{ cliccabile: a.testo }" :role="a.testo ? 'button' : undefined" :tabindex="a.testo ? 0 : undefined"
                @click="a.testo && (selezionata = a)" @keydown.enter="a.testo && (selezionata = a)"
              >
                <div class="meta">
                  <el-tag size="small" :type="coloreTipo[a.tipo]" effect="plain">{{ nomeTipo[a.tipo] ?? a.tipo }}</el-tag>
                  <el-tag v-if="a.direzione" size="small" type="info" effect="plain">{{ a.direzione }}</el-tag>
                  <span class="autore">{{ a.autore ?? 'sistema' }}</span>
                </div>
                <strong v-if="a.oggetto">{{ a.oggetto }}</strong>
                <p v-if="a.testo" class="corpo">{{ a.testo }}</p>
              </div>
            </el-timeline-item>
          </el-timeline>
          <div v-if="timeline.length > visibili" class="invia">
            <el-button @click="visibili += BLOCCO">Mostra altre attività ({{ timeline.length - visibili }})</el-button>
          </div>
          <el-empty v-else description="Nessuna attività." :image-size="60" />
        </el-card>
      </div>

      <el-drawer v-model="drawerAperto" direction="rtl" size="50%" :title="selezionata?.oggetto || (selezionata && (nomeTipo[selezionata.tipo] ?? selezionata.tipo))">
        <template v-if="selezionata">
          <div class="meta spazio">
            <el-tag size="small" :type="coloreTipo[selezionata.tipo]" effect="plain">{{ nomeTipo[selezionata.tipo] ?? selezionata.tipo }}</el-tag>
            <el-tag v-if="selezionata.direzione" size="small" type="info" effect="plain">{{ selezionata.direzione }}</el-tag>
            <span class="autore">{{ selezionata.autore ?? 'sistema' }} · {{ dataOra(selezionata.data) }}</span>
          </div>
          <iframe v-if="eHtml(selezionata.corpo)" class="email" :srcdoc="conFontBase(selezionata.corpo!)" sandbox="" title="Contenuto dell'attività" />
          <p v-else class="testo-pieno">{{ selezionata.testo }}</p>
        </template>
      </el-drawer>

      <el-dialog v-model="forzaAperta" title="Forza stato" width="28rem">
        <p>La forzatura salta le regole di transizione e viene registrata in timeline con il motivo.</p>
        <el-select v-model="forzaStato" placeholder="Nuovo stato" class="pieno spazio">
          <el-option v-for="s in altriStati" :key="s.id" :label="s.nome" :value="s.id" />
        </el-select>
        <el-input v-model="forzaMotivo" type="textarea" :rows="3" placeholder="Motivo (obbligatorio)" class="pieno" />
        <template #footer>
          <el-button @click="forzaAperta = false">Annulla</el-button>
          <el-button type="primary" :disabled="invio || forzaStato === null || !forzaMotivo.trim()" @click="forza">Forza</el-button>
        </template>
      </el-dialog>
    </template>
  </div>
</template>

<style scoped>
.pagina { max-width: 1400px; min-height: 200px; }
.testata { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; flex-wrap: wrap; }
.stato { vertical-align: middle; margin-left: 6px; }
.sotto { color: var(--el-text-color-secondary); margin: 0 0 12px; }
.descrizione { white-space: pre-wrap; background: var(--el-bg-color); border: 1px solid var(--el-border-color-light); border-radius: 4px; padding: 12px 16px; margin: 0 0 16px; }
.azioni { display: flex; gap: 8px; flex-wrap: wrap; }
.errore { margin: 12px 0; }
.griglia { display: grid; grid-template-columns: minmax(0, 3fr) minmax(0, 2fr); gap: 16px; align-items: start; }
@media (max-width: 1100px) { .griglia { grid-template-columns: minmax(0, 1fr); } }
.colonna { display: flex; flex-direction: column; gap: 16px; }
.pieno { width: 100%; }
.spazio { margin-bottom: 8px; }
.invia { display: flex; justify-content: flex-end; margin: 8px 0 20px; }
.evento { display: flex; flex-direction: column; gap: 4px; }
.meta { display: flex; align-items: center; gap: 6px; flex-wrap: wrap; }
.autore { color: var(--el-text-color-secondary); font-size: 13px; }
/* anteprima: 3 righe, il dettaglio completo è nel drawer */
.corpo { white-space: pre-wrap; overflow-wrap: anywhere; margin: 0; color: var(--el-text-color-regular); display: -webkit-box; -webkit-line-clamp: 3; line-clamp: 3; -webkit-box-orient: vertical; overflow: hidden; }
.cliccabile { cursor: pointer; border-radius: 4px; padding: 4px 6px; margin: -4px -6px; }
.cliccabile:hover, .cliccabile:focus-visible { background: var(--el-fill-color-light); outline: none; }
.testo-pieno { white-space: pre-wrap; overflow-wrap: anywhere; margin: 0; }
/* sfondo bianco fisso: le email sono pensate per sfondo chiaro anche col tema scuro */
.email { width: 100%; height: calc(100vh - 160px); border: 1px solid var(--el-border-color); border-radius: 4px; background: #fff; }
</style>
