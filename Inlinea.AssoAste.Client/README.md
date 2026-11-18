# Inlinea.AssoAste.Client

Back-office AssoAste: React 19 + Vite + TypeScript, TanStack (Router, Query, Table, Form), shadcn/ui (Base UI + Tailwind 4), Tiptap per l'editor dei modelli email. Gestore pacchetti **pnpm**.

Avvio, configurazione (`.env.local` con `VITE_API_URL`) e comandi sono nel [README principale](../README.md).

## Struttura

| Percorso | Contenuto |
|---|---|
| `src/api.ts` | chiamate al Backend, token JWT (login di dominio, impersonificazione), tipi DTO |
| `src/router.tsx` | rotte (hash history: su IIS niente rewrite), permesso richiesto da ogni pagina, pagine secondarie caricate su richiesta |
| `src/lib/auth.ts` | profilo `/api/me` (TanStack Query) e controllo permessi |
| `src/components/RootLayout.tsx` | stati del profilo (negato, errore, uscito), sidebar, tema, banner di impersonificazione |
| `src/components/ui/` | componenti shadcn generati (`pnpm dlx shadcn@latest add <nome>`): si modificano qui |
| `src/views/` | una vista per pagina |

`dist/` è tracciata da git: `pnpm build` la riscrive.
