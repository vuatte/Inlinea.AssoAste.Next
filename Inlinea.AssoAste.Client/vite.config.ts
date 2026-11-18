/// <reference types="vitest/config" />
import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Porta fissa 5173: è quella ammessa dal CORS di sviluppo del Backend.
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': path.resolve(import.meta.dirname, './src') } },
  server: { port: 5173, strictPort: true },
  // jsdom: api.ts usa sessionStorage; fetch è simulato nei test
  test: { environment: 'jsdom', include: ['src/**/*.test.ts'] },
})
