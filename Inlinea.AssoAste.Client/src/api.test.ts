import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

// api.ts legge il token da sessionStorage all'import: ogni test ricarica il modulo con lo storage che gli serve.
async function caricaApi() {
  vi.resetModules()
  return import('./api')
}

const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
/** fetch simulato: risponde nell'ordine dato e registra url e header Authorization di ogni chiamata. */
function simulaFetch(...risposte: Response[]) {
  const chiamate: { url: string; auth: string | null }[] = []
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    // solo il percorso: VITE_API_URL di .env.local (se c'è) aggiunge l'host del Backend
    chiamate.push({ url: new URL(url, 'http://x').pathname, auth: new Headers(init?.headers).get('Authorization') })
    const r = risposte.shift()
    if (!r) throw new Error(`chiamata inattesa a ${url}`)
    return r
  }))
  return chiamate
}

beforeEach(() => sessionStorage.clear())
afterEach(() => vi.unstubAllGlobals())

describe('api', () => {
  it('senza token fa prima il login di dominio, poi la chiamata con il Bearer', async () => {
    const chiamate = simulaFetch(json(200, { access_token: 'T1' }), json(200, { ok: true }))
    const { api } = await caricaApi()

    expect(await api('/api/me')).toEqual({ ok: true })
    expect(chiamate.map(c => c.url)).toEqual(['/auth/token', '/api/me'])
    expect(chiamate[1].auth).toBe('Bearer T1')
    expect(sessionStorage.getItem('token')).toBe('T1')
  })

  it('su 401 rifà il login e ripete la chiamata una sola volta', async () => {
    sessionStorage.setItem('token', 'SCADUTO')
    const chiamate = simulaFetch(json(401, {}), json(200, { access_token: 'NUOVO' }), json(200, { ok: true }))
    const { api } = await caricaApi()

    expect(await api('/api/me')).toEqual({ ok: true })
    expect(chiamate.map(c => c.auth)).toEqual(['Bearer SCADUTO', null, 'Bearer NUOVO'])
  })

  it('un secondo 401 non va in loop: esce con ApiError 401', async () => {
    sessionStorage.setItem('token', 'SCADUTO')
    const chiamate = simulaFetch(json(401, {}), json(200, { access_token: 'NUOVO' }), json(401, {}))
    const { api, ApiError } = await caricaApi()

    const errore: unknown = await api('/api/me').catch(e => e)
    expect(errore).toBeInstanceOf(ApiError)
    expect(errore).toMatchObject({ status: 401 })
    expect(chiamate).toHaveLength(3)
  })

  it("impersonificazione scaduta: ripristina il token dell'Admin, avvisa e NON ripete la chiamata", async () => {
    sessionStorage.setItem('token', 'IMPERSONATO')
    sessionStorage.setItem('token_originale', 'ADMIN')
    const chiamate = simulaFetch(json(401, {}))
    const { api, alScadereImpersonificazione, staImpersonando } = await caricaApi()
    const avviso = vi.fn()
    alScadereImpersonificazione(avviso)

    await expect(api('/api/prodotti', { method: 'POST', body: '{}' })).rejects.toMatchObject({ status: 401, message: expect.stringContaining('Impersonificazione scaduta') })
    expect(chiamate).toHaveLength(1) // la POST non viene rifatta come Admin
    expect(sessionStorage.getItem('token')).toBe('ADMIN')
    expect(staImpersonando()).toBe(false)
    expect(avviso).toHaveBeenCalledOnce()
  })

  it('impersona: se il Backend rifiuta, il token corrente resta e non parte un nuovo login', async () => {
    sessionStorage.setItem('token', 'ADMIN')
    const chiamate = simulaFetch(json(409, { detail: 'Stai già visualizzando come un altro utente.' }))
    const { impersona, staImpersonando } = await caricaApi()

    await expect(impersona('DOM\\mario')).rejects.toMatchObject({ status: 409, message: 'Stai già visualizzando come un altro utente.' })
    expect(sessionStorage.getItem('token')).toBe('ADMIN')
    expect(staImpersonando()).toBe(false)
    expect(chiamate).toHaveLength(1)
  })

  it("impersona riuscita: il token dell'Admin va in token_originale, terminaImpersonificazione lo ripristina", async () => {
    sessionStorage.setItem('token', 'ADMIN')
    simulaFetch(json(200, { access_token: 'MARIO' }))
    const { impersona, terminaImpersonificazione, staImpersonando } = await caricaApi()

    await impersona('DOM\\mario')
    expect(sessionStorage.getItem('token')).toBe('MARIO')
    expect(staImpersonando()).toBe(true)
    terminaImpersonificazione()
    expect(sessionStorage.getItem('token')).toBe('ADMIN')
    expect(staImpersonando()).toBe(false)
  })

  it('errore del Backend: il messaggio è il detail del problem+json', async () => {
    sessionStorage.setItem('token', 'T')
    simulaFetch(json(400, { detail: 'Il nome è obbligatorio.' }))
    const { api } = await caricaApi()

    await expect(api('/api/prodotti', { method: 'POST', body: '{}' })).rejects.toMatchObject({ status: 400, message: 'Il nome è obbligatorio.' })
  })

  it('204 restituisce undefined senza leggere il corpo', async () => {
    sessionStorage.setItem('token', 'T')
    simulaFetch(new Response(null, { status: 204 }))
    const { api } = await caricaApi()

    expect(await api('/api/ruoli/1', { method: 'DELETE' })).toBeUndefined()
  })
})
