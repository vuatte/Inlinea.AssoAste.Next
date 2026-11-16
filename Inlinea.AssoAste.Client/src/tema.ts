import { ref, watch } from 'vue'

const CHIAVE = 'tema'

function leggi(): boolean {
  try {
    const salvato = localStorage.getItem(CHIAVE)
    if (salvato) return salvato === 'scuro'
  } catch { /* localStorage non disponibile (navigazione privata): si segue il sistema */ }
  return window.matchMedia?.('(prefers-color-scheme: dark)').matches ?? false
}

/** true = tema scuro. Condiviso da tutta l'app; si ricorda la scelta, altrimenti segue quella del sistema operativo. */
export const scuro = ref(leggi())

function applica(v: boolean) {
  document.documentElement.classList.toggle('dark', v) // la classe `dark` attiva le variabili scure di Element Plus
  try { localStorage.setItem(CHIAVE, v ? 'scuro' : 'chiaro') } catch { /* preferenza non salvata */ }
}

/** Da chiamare una volta all'avvio, prima del mount, per evitare il lampo del tema chiaro. */
export function avviaTema() {
  applica(scuro.value)
  watch(scuro, applica)
}
