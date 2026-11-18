# CLAUDE.md

Guida per Claude Code in questa cartella. UI, commenti e nomi di dominio sono in italiano; rispondi in italiano.

## Panoramica

Uscita dal CRM Dynamics: nuovo back-office AssoAste (aste giudiziarie) con DB proprio (SQL Server). Cartella **separata** dal repo legacy `..\Inlinea.AssoAste` (sito MVC .NET Framework 4.8 + vecchia WebAPI, che resta com'è finché il nuovo backend non è pronto; il sito si adegua per ultimo cambiando l'URL base di `ApiService`).

| Progetto | Ruolo |
|---|---|
| `Inlinea.AssoAste.Backend` | ASP.NET Core .NET 10 (minimal API, EF Core 10 SQL Server, Serilog, JWT + Negotiate su `/auth/*`), IIS in-process. |
| `Inlinea.AssoAste.Backend.Tests` | xUnit con provider InMemory. |
| `Inlinea.AssoAste.Client` | React 19 + Vite + TS, TanStack (Router, Query, Table, Form), shadcn/ui (Base UI + Tailwind 4), Tiptap. Sostituisce il primo client Vue + Element Plus (nella storia git). Gestore pacchetti **pnpm**. |

Solution: `Inlinea.AssoAste.Next.slnx`. Sviluppo anche con VS Code (`.vscode/launch.json`: compound "Backend + Client").

## Da dove ripartire

Leggi **`docs/superpowers/HANDOFF-nuovo-backend-client.md`** (stato per fase, cosa non è verificato, prossimi passi), poi spec/piani in `docs/superpowers/{specs,plans}/`. Piano di architettura originale: `~/.claude/plans/si-in-realt-i-tingly-parasol.md`. La memoria di Claude per questa cartella è in `~/.claude/projects/C--Users-a-vuat-source-repos-Inlinea-AssoAste-Next/memory/`.

## Comandi

```bash
dotnet build Inlinea.AssoAste.Backend
dotnet test Inlinea.AssoAste.Backend.Tests -c Release   # Backend fermo: Debug è bloccato se in esecuzione
cd Inlinea.AssoAste.Client && pnpm install && pnpm dev   # pnpm build = tsc + vite; pnpm lint; pnpm test; pnpm test:e2e (sola lettura, Backend avviato)
```

DB: `Inlinea.AssoAste.Backend/scripts/aggiorna-db.ps1` (migration idempotenti, da account con diritti di scrittura); segreti: `scripts/imposta-segreti-opencluster.ps1` e user-secrets (`Jwt:SigningKey`, `Auth:BootstrapAdmins`, `OpenCluster:*`). Mai valori reali nel repo.

## Convenzioni

- `docs/superpowers/` e `.superpowers/` sono ignorati da git: **non committare** spec/piani/handoff generati.
- L'utente (a.vuat) committa spesso da solo: controllare `git log`, non solo `git status`.
- Le tabelle legacy `Anagrafica`/`AnagraficaRicercaSalvata` sono lette in sola lettura dallo stesso DB `ASSOASTE`; nomi colonna non ancora verificati sul DB reale.
- Hook GateGuard: la prima creazione/comando di sessione può richiedere di dichiarare richiesta e scopo; basta riportarli e rilanciare.
- Il Client committa `dist/` (tracciato): la build lo riscrive.
