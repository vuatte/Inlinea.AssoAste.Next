import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider } from '@tanstack/react-router'
import { ThemeProvider } from 'next-themes'
import { toast } from 'sonner'
import { ConfermaHost } from '@/components/conferma'
import { Toaster } from '@/components/ui/sonner'
import { TooltipProvider } from '@/components/ui/tooltip'
import { alScadereImpersonificazione, ApiError } from '@/api'
import { dopoCambioUtente } from '@/lib/auth'
import { creaRouter } from '@/router'
import './index.css'

const queryClient = new QueryClient({
  defaultOptions: {
    // un errore 4xx (permesso, validazione, non trovato) non migliora riprovando
    queries: { retry: (n, e) => !(e instanceof ApiError && e.status < 500) && n < 2 },
  },
})
const router = creaRouter(queryClient)

// 401 con token di impersonificazione: api.ts ha già ripristinato il token originale; qui si ricarica il profilo reale.
alScadereImpersonificazione(() => {
  toast.warning('Impersonificazione scaduta: sei tornato al tuo utente.')
  void dopoCambioUtente(queryClient, router)
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ThemeProvider attribute="class" defaultTheme="system" enableSystem disableTransitionOnChange>
      <QueryClientProvider client={queryClient}>
        <TooltipProvider>
          <RouterProvider router={router} />
          <Toaster richColors />
          <ConfermaHost />
        </TooltipProvider>
      </QueryClientProvider>
    </ThemeProvider>
  </StrictMode>,
)
