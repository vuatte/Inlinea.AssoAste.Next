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
  await expect(page.getByText(/^(Assegnata a:|Non assegnata)/)).toBeVisible()
  await page.locator('main a[href*="/clienti/"]').first().click()
  await expect(page.locator('main h1').first()).toBeVisible()
  expect(errori).toEqual([])
})

// I filtri aggiornano l'URL con replace (niente cronologia): l'URL cambia "da fuori" restando sulla pagina cliccando di nuovo la voce di menu.
for (const [nome, percorso, casella, voce] of [
  ['Richieste', '/', 'Cerca', 'Richieste'],
  ['Utenti con ricerche', '/clienti/utenti-ricerche', /Cerca utente/, 'Utenti con ricerche'],
] as const) {
  test(`${nome}: se l'URL cambia restando sulla pagina, la casella di ricerca si riallinea`, async ({ page }) => {
    await page.goto('/#' + percorso)
    const input = page.getByRole('textbox', { name: casella }).or(page.getByPlaceholder(casella)).first()
    await input.fill('zzzz')
    await expect(page).toHaveURL(/q=zzzz/)
    await page.getByRole('link', { name: voce, exact: true }).click()
    await expect(page).not.toHaveURL(/q=/)
    await expect(input).toHaveValue('')
  })
}

test('Prodotti: campi numerici in formato italiano con ± e ricerca del componente (senza salvare)', async ({ page }) => {
  await page.goto('/#/configurazione/prodotti')
  await page.getByRole('button', { name: 'Nuovo prodotto' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByLabel('Aliquota IVA (%) *')).toHaveValue('22,00')
  await dialog.getByLabel('Prezzo (€, IVA esclusa) *').fill('12,345')
  await dialog.getByLabel('Prezzo (€, IVA esclusa) *').blur()
  await expect(dialog.getByLabel('Prezzo (€, IVA esclusa) *')).toHaveValue('12,35')
  await dialog.getByRole('button', { name: 'Aggiungi componente' }).click()
  await dialog.getByRole('button', { name: 'Aumenta' }).last().click()
  await expect(dialog.getByLabel('Quantità')).toHaveValue('2')
  await dialog.getByRole('combobox', { name: 'Prodotto' }).fill('zzzz-nessuno')
  await expect(page.getByText('Nessun prodotto trovato.')).toBeVisible()
  await page.keyboard.press('Escape')
  await dialog.getByRole('button', { name: 'Annulla' }).click()
  await expect(dialog).toHaveCount(0)
})

test('Richieste: schede per stato con conteggi', async ({ page }) => {
  await page.goto('/')
  const schede = page.getByRole('tablist', { name: 'Filtra per stato' })
  await expect(schede.getByRole('tab', { name: /^Tutte \d+$/ })).toBeVisible()
  await expect(schede.getByRole('tab', { name: /^Le mie \d+$/ })).toBeVisible()
  await expect(schede.getByRole('tab', { name: /^In attesa di attivazione \d+$/ })).toBeVisible()
  await expect(schede.getByRole('tab', { name: /^Tutte/ })).toHaveAttribute('aria-selected', 'true')
})

test('Richieste: "Le mie" filtra per assegnatario', async ({ page }) => {
  await page.goto('/')
  const mie = page.getByRole('tab', { name: /^Le mie/ })
  await mie.click()
  await expect(page).toHaveURL(/assegnatoA=me/)
  await expect(mie).toHaveAttribute('aria-selected', 'true')
})

test('Richieste: "Tutte" dopo "Le mie" torna a tutte le pratiche', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /^Le mie/ }).click()
  await expect(page).toHaveURL(/assegnatoA=me/)
  const tutte = page.getByRole('tab', { name: /^Tutte/ })
  await tutte.click()
  await expect(page).not.toHaveURL(/assegnatoA=/)
  await expect(tutte).toHaveAttribute('aria-selected', 'true')
})

test('Richieste: ordinamento da intestazione', async ({ page }) => {
  await page.goto('/')
  const cliente = page.getByRole('button', { name: /^Cliente/ })
  await cliente.click()
  await expect(page).toHaveURL(/sort=cliente/)
  await expect(cliente).toHaveAccessibleName(/ordinata in modo crescente/)
  await cliente.click()
  await expect(page).toHaveURL(/sort=-cliente/)
  // la colonna del predefinito (Creata, decrescente) al primo clic passa al crescente
  await page.getByRole('button', { name: /^Creata/ }).click()
  await expect(page).toHaveURL(/sort=creatoIl/)
})

test('Utenti con ricerche: la colonna predefinita passa al crescente al primo clic', async ({ page }) => {
  await page.goto('/#/clienti/utenti-ricerche')
  await page.getByRole('button', { name: /^Ultima visualizzazione/ }).click()
  await expect(page).toHaveURL(/sort=ultimaVisualizzazione/)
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
