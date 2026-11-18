import { expect, test, type Page } from '@playwright/test'

// Giro di SOLA LETTURA su tutte le pagine: il DB ha dati reali, quindi nessun salvataggio, eliminazione, invio o impersonificazione.
// Richiede un utente con tutti i permessi delle pagine elencate.

/** Errori in console durante il test. */
function raccogliErrori(page: Page) {
  const errori: string[] = []
  page.on('console', m => { if (m.type() === 'error') errori.push(m.text()) })
  page.on('pageerror', e => errori.push(e.message))
  return errori
}

const pagine = [
  ['Richieste', '/'],
  ['Utenti con ricerche', '/clienti/utenti-ricerche'],
  ['Accessi: utenti', '/accessi/utenti'],
  ['Accessi: ruoli', '/accessi/ruoli'],
  ['Modelli email', '/configurazione/modelli-email'],
  ['Prodotti', '/configurazione/prodotti'],
] as const

for (const [nome, percorso] of pagine) {
  test(`${nome} si apre senza errori`, async ({ page }) => {
    const errori = raccogliErrori(page)
    await page.goto('/#' + percorso)
    await expect(page.locator('main h1').first()).toBeVisible()
    await expect(page.getByText('Accesso negato')).toHaveCount(0)
    await page.waitForLoadState('networkidle')
    expect(errori).toEqual([])
  })
}

test("dall'elenco richieste si aprono dettaglio e scheda cliente", async ({ page }) => {
  const errori = raccogliErrori(page)
  await page.goto('/')
  await page.locator('tbody tr a[href*="/richieste/"]').first().click()
  await expect(page.getByText('Timeline')).toBeVisible()
  await page.locator('main a[href*="/clienti/"]').first().click()
  await expect(page.locator('main h1').first()).toBeVisible()
  expect(errori).toEqual([])
})

test("il tema scuro si attiva dall'interruttore e resta dopo il ricaricamento", async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' })
  await page.goto('/')
  const html = page.locator('html')
  await expect(html).not.toHaveClass(/dark/)
  await page.getByRole('switch', { name: 'Tema scuro' }).click()
  await expect(html).toHaveClass(/dark/)
  await page.reload()
  await expect(html).toHaveClass(/dark/)
})

test("un modello email si apre con l'editor", async ({ page }) => {
  const errori = raccogliErrori(page)
  await page.goto('/#/configurazione/modelli-email')
  await page.locator('main a[href*="/modelli-email/"]').first().click()
  // anche mittente, destinatari e oggetto sono editor Tiptap: quello del testo è l'ultimo della pagina
  await expect(page.locator('.ProseMirror').last()).toBeVisible()
  await expect(page.locator('.ProseMirror').last()).not.toBeEmpty()
  expect(errori).toEqual([])
})
