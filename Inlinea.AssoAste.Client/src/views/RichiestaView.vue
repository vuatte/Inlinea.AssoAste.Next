<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { api, type Attivita, type Dettaglio, type Stato } from '../api'

const props = defineProps<{ id: string }>()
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
  } catch (e) { errore.value = messaggio(e) }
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
const euro = (n: number) => n.toLocaleString('it-IT', { style: 'currency', currency: 'EUR' })

onMounted(carica)
</script>

<template>
  <RouterLink to="/">← Richieste</RouterLink>
  <el-alert v-if="errore" :title="errore" type="error" show-icon :closable="false" class="errore" />

  <template v-if="d">
    <h1>{{ d.ticket }} <el-tag>{{ d.stato }}</el-tag></h1>
    <p>{{ d.titolo }}</p>

    <div class="griglia">
      <section>
        <h2>Cliente</h2>
        <p>{{ cliente }}<br />{{ d.contatto.email }}<br />{{ d.contatto.cellulare }}</p>
        <h2>Procedura</h2>
        <p>N. {{ d.numeroProcedura ?? '—' }} / {{ d.annoProcedura ?? '—' }} · Lotto {{ d.lotto ?? '—' }} · Asta {{ d.idAsta ?? '—' }}</p>
        <h2>Contratto e pagamento</h2>
        <p>Contratto: {{ d.contratto ?? '—' }}<br />Pagamento: {{ d.pagamento ?? '—' }}<br />Notifica post-firma: {{ d.notificaPostFirma ?? '—' }}</p>
        <h2>Prodotti</h2>
        <ul>
          <li v-for="(r, i) in d.righe" :key="i">{{ r.nome }} — {{ r.quantita }} × {{ euro(r.prezzo) }} (IVA {{ r.aliquotaIva }}%)</li>
          <li v-if="!d.righe.length">Nessun prodotto.</li>
        </ul>
        <h2>Stato</h2>
        <div class="azioni">
          <el-button v-for="a in d.azioni" :key="a" type="primary" size="small" :disabled="invio" @click="applica(a)">{{ etichette[a] ?? a }}</el-button>
          <el-button size="small" :disabled="invio" @click="apriForza">Forza stato…</el-button>
        </div>
      </section>

      <section>
        <h2>Timeline</h2>
        <el-input v-model="nota" type="textarea" :rows="3" autosize placeholder="Aggiungi una nota interna" class="nota" />
        <el-button type="primary" size="small" :disabled="invio || !nota.trim()" @click="aggiungiNota">Aggiungi nota</el-button>
        <ul class="timeline">
          <li v-for="a in timeline" :key="a.id">
            <small>{{ dataOra(a.data) }} · {{ a.autore ?? 'sistema' }} · {{ a.tipo }}</small>
            <strong v-if="a.oggetto">{{ a.oggetto }}</strong>
            <p v-if="a.corpo">{{ a.corpo }}</p>
          </li>
          <li v-if="!timeline.length">Nessuna attività.</li>
        </ul>
      </section>
    </div>

    <el-dialog v-model="forzaAperta" title="Forza stato" width="28rem">
      <p>La forzatura salta le regole di transizione e viene registrata in timeline con il motivo.</p>
      <el-select v-model="forzaStato" placeholder="Nuovo stato" class="pieno">
        <el-option v-for="s in altriStati" :key="s.id" :label="s.nome" :value="s.id" />
      </el-select>
      <el-input v-model="forzaMotivo" type="textarea" :rows="3" placeholder="Motivo (obbligatorio)" class="pieno" />
      <template #footer>
        <el-button @click="forzaAperta = false">Annulla</el-button>
        <el-button type="primary" :disabled="invio || forzaStato === null || !forzaMotivo.trim()" @click="forza">Forza</el-button>
      </template>
    </el-dialog>
  </template>
</template>

<style scoped>
.griglia { display: grid; grid-template-columns: 1fr 1fr; gap: 2rem; }
@media (max-width: 900px) { .griglia { grid-template-columns: 1fr; } }
.azioni { display: flex; gap: 0.5rem; flex-wrap: wrap; }
.nota, .pieno { width: 100%; margin-bottom: 0.5rem; }
.errore { margin: 1rem 0; }
.timeline { list-style: none; padding: 0; }
.timeline li { border-left: 3px solid var(--el-color-primary); padding: 0 0 1rem 0.75rem; display: flex; flex-direction: column; }
</style>
