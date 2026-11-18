import { defineConfig } from '@playwright/test'

// Test end-to-end di sola lettura contro il Backend vero (avvialo prima: https://localhost:7064). Solo in locale: serve il login di dominio Windows.
export default defineConfig({
  testDir: 'e2e',
  timeout: 60_000,
  use: {
    baseURL: 'http://localhost:5173',
    // Edge è sempre presente su Windows: nessun browser da scaricare. Negotiate abilitato verso localhost per il login AD.
    channel: 'msedge',
    launchOptions: { args: ['--auth-server-allowlist=localhost', '--auth-negotiate-delegate-allowlist=localhost'] },
    screenshot: 'only-on-failure',
  },
  webServer: { command: 'pnpm dev', url: 'http://localhost:5173', reuseExistingServer: true },
})
