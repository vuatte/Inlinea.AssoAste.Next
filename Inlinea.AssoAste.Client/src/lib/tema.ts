import { useSyncExternalStore } from 'react'

// Tema chiaro/scuro: classe `dark` su <html> (la leggono le variabili di shadcn). Scelta salvata; senza scelta segue il sistema operativo.
export type Tema = 'light' | 'dark'

const CHIAVE = 'tema'
const sistema = window.matchMedia?.('(prefers-color-scheme: dark)')
const ascoltatori = new Set<() => void>()

function leggi(): Tema {
  try {
    const salvato = localStorage.getItem(CHIAVE)
    if (salvato === 'light' || salvato === 'dark') return salvato
  } catch { /* localStorage non disponibile (navigazione privata): si segue il sistema */ }
  return sistema?.matches ? 'dark' : 'light'
}

function applica() {
  document.documentElement.classList.toggle('dark', leggi() === 'dark')
  ascoltatori.forEach(f => f())
}

/** Da chiamare una volta prima del render, per evitare il lampo del tema chiaro. */
export function avviaTema() {
  applica()
  sistema?.addEventListener('change', applica)
}

export function impostaTema(tema: Tema) {
  try { localStorage.setItem(CHIAVE, tema) } catch { /* scelta valida solo per questa sessione */ }
  applica()
}

export const useTema = () => useSyncExternalStore(cb => { ascoltatori.add(cb); return () => ascoltatori.delete(cb) }, leggi)
