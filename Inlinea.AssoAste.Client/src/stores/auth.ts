import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { alScadereImpersonificazione, api, ApiError, impersona, logout, terminaImpersonificazione, type Me } from '../api'
import router, { verificaRotta } from '../router'

export type { Me }

export const useAuth = defineStore('auth', () => {
  const me = ref<Me | null>(null)
  // negato = 403 (utente disattivato o senza nome); errore = rete/altro, con possibilità di riprovare
  // disconnesso = l'utente ha premuto "Esci": il token è stato dimenticato e si resta su una schermata di uscita
  const stato = ref<'nuovo' | 'caricato' | 'negato' | 'errore' | 'disconnesso'>('nuovo')
  let richiesta: Promise<void> | null = null

  async function ricarica() {
    stato.value = 'nuovo'
    try {
      me.value = await api<Me>('/api/me')
      stato.value = 'caricato'
    } catch (e) {
      me.value = null
      stato.value = e instanceof ApiError && e.status === 403 ? 'negato' : 'errore'
    }
  }

  /** Idempotente: chiamate concorrenti condividono la stessa richiesta; carica una sola volta per sessione. */
  function carica(): Promise<void> {
    if (stato.value !== 'nuovo') return Promise.resolve() // errore incluso: niente loop, si riprova con ricarica()
    return forza()
  }

  /** Forza un nuovo caricamento (pulsante "Riprova"). */
  function forza(): Promise<void> {
    return (richiesta ??= ricarica().finally(() => { richiesta = null }))
  }

  let aggiornamento: Promise<void> | null = null
  /** Aggiornamento silenzioso del profilo: non tocca `stato` (la pagina non si smonta); se fallisce resta il profilo precedente. Un 403 → 'negato'. */
  function aggiorna(): Promise<void> {
    return (aggiornamento ??= (async () => {
      try {
        me.value = await api<Me>('/api/me')
      } catch (e) {
        if (e instanceof ApiError && e.status === 403) { me.value = null; stato.value = 'negato' }
      }
    })().finally(() => { aggiornamento = null }))
  }

  /** Esce da questa scheda: dimentica token e profilo. "Accedi di nuovo" (ricarica) rifà il login di dominio automatico. */
  function esci() {
    logout()
    me.value = null
    stato.value = 'disconnesso'
  }

  const can = (permesso: string) => stato.value === 'caricato' && !!me.value?.permessi.includes(permesso)

  const impersonando = computed(() => !!me.value?.impersonatoDa)

  // Dopo il cambio di token i permessi sono altri: ricarico il profilo e riparto dalla home (la guardia sceglie la prima pagina consentita).
  async function dopoCambioUtente() {
    await ricarica()
    await router.replace('/')
    await verificaRotta()
  }

  /** Lancia ApiError col messaggio del Backend se non consentito; in quel caso il token resta quello corrente. */
  async function visualizzaCome(account: string) {
    await impersona(account)
    await dopoCambioUtente()
  }

  async function tornaAlMioUtente() {
    terminaImpersonificazione()
    await dopoCambioUtente()
  }

  // 401 con token di impersonificazione: api.ts ha gia' ripristinato il token originale; qui si ricarica il profilo reale.
  alScadereImpersonificazione(() => {
    ElMessage.warning('Impersonificazione scaduta: sei tornato al tuo utente.')
    void dopoCambioUtente()
  })

  return { me, stato, carica, ricarica: forza, aggiorna, esci, can, impersonando, visualizzaCome, tornaAlMioUtente }
})
