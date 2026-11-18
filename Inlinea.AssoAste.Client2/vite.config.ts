import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Porta 5174: il client Vue resta su 5173 finché questo non lo sostituisce (entrambe ammesse dal CORS di sviluppo del Backend).
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': path.resolve(import.meta.dirname, './src') } },
  server: { port: 5174, strictPort: true },
})
