import { describe, expect, it } from 'vitest'
import { isRedirect } from '@tanstack/react-router'
import type { QueryClient } from '@tanstack/react-query'
import type { Me } from '@/api'
import { guardiaHome, richiede } from './auth'

/** Contesto di route con un profilo già caricato (o un /api/me fallito se `me` è un Error). */
const contesto = (me: Me | Error) => ({
  context: { queryClient: { ensureQueryData: async () => { if (me instanceof Error) throw me; return me } } as unknown as QueryClient },
})
const utente = (...permessi: string[]): Me => ({ account: 'DOM\\u', nome: 'U', ruoli: [], permessi, impersonatoDa: null })

/** Esito della guardia: undefined se passa, altrimenti la destinazione del redirect. */
async function esito(p: Promise<void>) {
  try { await p; return undefined } catch (e) {
    if (isRedirect(e)) return e.options.to
    throw e
  }
}

describe('richiede', () => {
  it('con il permesso la route si apre', async () => {
    expect(await esito(richiede('prodotti.gestisci')(contesto(utente('prodotti.gestisci'))))).toBeUndefined()
  })
  it('senza il permesso va su /accesso-negato', async () => {
    expect(await esito(richiede('prodotti.gestisci')(contesto(utente('richieste.visualizza'))))).toBe('/accesso-negato')
  })
  it('se /api/me fallisce non reindirizza: il layout mostra il messaggio (negato o Riprova)', async () => {
    expect(await esito(richiede('prodotti.gestisci')(contesto(new Error('403'))))).toBeUndefined()
  })
})

describe('guardiaHome', () => {
  it('con richieste.visualizza resta sulla home', async () => {
    expect(await esito(guardiaHome(contesto(utente('richieste.visualizza', 'ricerche.visualizza'))))).toBeUndefined()
  })
  it('solo con ricerche.visualizza va su Utenti con ricerche', async () => {
    expect(await esito(guardiaHome(contesto(utente('ricerche.visualizza'))))).toBe('/clienti/utenti-ricerche')
  })
  it('senza nessuno dei due va su /accesso-negato', async () => {
    expect(await esito(guardiaHome(contesto(utente('prodotti.gestisci'))))).toBe('/accesso-negato')
  })
})
