import type { QueryClient } from '@tanstack/react-query'
import { createHashHistory, createRootRouteWithContext, createRoute, createRouter, lazyRouteComponent, type RouteComponent } from '@tanstack/react-router'
import { guardiaHome, richiede } from '@/lib/auth'
import { RootLayout } from '@/components/RootLayout'
import { AccessoNegatoView } from '@/views/AccessoNegatoView'
import { RichiesteView, type RicercaRichieste } from '@/views/RichiesteView'
import { RichiestaView } from '@/views/RichiestaView'
import type { RicercaUtenti } from '@/views/clienti/UtentiRicercheView'

// Pagine secondarie caricate su richiesta (Tiptap & co. fuori dal bundle iniziale); Richieste resta nel bundle perché è la home.
const NuovaRichiestaView = lazyRouteComponent(() => import('@/views/NuovaRichiestaView'), 'NuovaRichiestaView')
const ClienteView = lazyRouteComponent(() => import('@/views/clienti/ClienteView'), 'ClienteView')
const UtentiRicercheView = lazyRouteComponent(() => import('@/views/clienti/UtentiRicercheView'), 'UtentiRicercheView')
const UtentiAccessiView = lazyRouteComponent(() => import('@/views/accessi/UtentiAccessiView'), 'UtentiAccessiView')
const RuoliView = lazyRouteComponent(() => import('@/views/accessi/RuoliView'), 'RuoliView')
const ModelliEmailView = lazyRouteComponent(() => import('@/views/configurazione/ModelliEmailView'), 'ModelliEmailView')
const ModelloEmailView = lazyRouteComponent(() => import('@/views/configurazione/ModelloEmailView'), 'ModelloEmailView')
const ProdottiView = lazyRouteComponent(() => import('@/views/configurazione/ProdottiView'), 'ProdottiView')
const DestinatariStaffView = lazyRouteComponent(() => import('@/views/configurazione/DestinatariStaffView'), 'DestinatariStaffView')
const ImpostazioniView = lazyRouteComponent(() => import('@/views/configurazione/ImpostazioniView'), 'ImpostazioniView')
const ModelloContrattoView = lazyRouteComponent(() => import('@/views/configurazione/ModelloContrattoView'), 'ModelloContrattoView')

type Contesto = { queryClient: QueryClient }

const root = createRootRouteWithContext<Contesto>()({ component: RootLayout })

export const numero = (v: unknown) => (v === undefined || v === '' || !Number.isInteger(Number(v)) ? undefined : Number(v))

const richieste = createRoute({
  getParentRoute: () => root,
  path: '/',
  beforeLoad: guardiaHome,
  // filtri e pagina nell'URL: si possono condividere e sopravvivono al "indietro" dal dettaglio
  validateSearch: (s: Record<string, unknown>): RicercaRichieste => ({
    page: numero(s.page),
    pageSize: numero(s.pageSize),
    q: typeof s.q === 'string' && s.q ? s.q : undefined,
    statoId: numero(s.statoId),
    sort: typeof s.sort === 'string' && s.sort ? s.sort : undefined,
    assegnatoA: typeof s.assegnatoA === 'string' && s.assegnatoA ? s.assegnatoA : undefined,
  }),
  component: RichiesteView,
})

// generico sul percorso: con `string` il router perderebbe le route tipizzate (Link/params)
const pagina = <P extends string>(path: P, permesso: string, component: RouteComponent) =>
  createRoute({ getParentRoute: () => root, path, beforeLoad: richiede(permesso), component })

const richiesta = pagina('/richieste/$id', 'richieste.visualizza', RichiestaView)
const nuovaRichiesta = createRoute({
  getParentRoute: () => root,
  path: '/richieste/nuova',
  beforeLoad: richiede('richieste.gestisci'),
  // ?cliente=<id contatto>: arrivo dalla scheda cliente, form precompilato e richiesta collegata a lui
  validateSearch: (s: Record<string, unknown>): { cliente?: string } => ({ cliente: typeof s.cliente === 'string' && s.cliente ? s.cliente : undefined }),
  component: NuovaRichiestaView,
})
const utentiRicerche = createRoute({
  getParentRoute: () => root,
  path: '/clienti/utenti-ricerche',
  beforeLoad: richiede('ricerche.visualizza'),
  validateSearch: (s: Record<string, unknown>): RicercaUtenti => ({
    page: numero(s.page),
    pageSize: numero(s.pageSize),
    q: typeof s.q === 'string' && s.q ? s.q : undefined,
    comune: typeof s.comune === 'string' && s.comune ? s.comune : undefined,
    tipologia: numero(s.tipologia),
    prezzoMin: numero(s.prezzoMin),
    prezzoMax: numero(s.prezzoMax),
    sort: typeof s.sort === 'string' && s.sort ? s.sort : undefined,
  }),
  component: UtentiRicercheView,
})
const cliente = pagina('/clienti/$id', 'clienti.visualizza', ClienteView)
const accessiUtenti = pagina('/accessi/utenti', 'accessi.gestisci', UtentiAccessiView)
const accessiRuoli = pagina('/accessi/ruoli', 'accessi.gestisci', RuoliView)
const modelliEmail = pagina('/configurazione/modelli-email', 'email.modelli.gestisci', ModelliEmailView)
const modelloEmail = pagina('/configurazione/modelli-email/$codice', 'email.modelli.gestisci', ModelloEmailView)
const prodotti = pagina('/configurazione/prodotti', 'prodotti.gestisci', ProdottiView)
const destinatariStaff = pagina('/configurazione/destinatari-staff', 'notifiche.destinatari.gestisci', DestinatariStaffView)
const modelloContratto = pagina('/configurazione/modello-contratto', 'email.modelli.gestisci', ModelloContrattoView)
const impostazioni = pagina('/configurazione/impostazioni', 'impostazioni.gestisci', ImpostazioniView)
const accessoNegato = createRoute({ getParentRoute: () => root, path: '/accesso-negato', component: AccessoNegatoView })

export function creaRouter(queryClient: QueryClient) {
  return createRouter({
    routeTree: root.addChildren([
      richieste, richiesta, nuovaRichiesta, utentiRicerche, cliente, accessiUtenti, accessiRuoli, modelliEmail, modelloEmail, modelloContratto, prodotti, destinatariStaff, impostazioni, accessoNegato,
    ]),
    // Hash history: su IIS non serve nessuna regola di rewrite per le route della SPA.
    history: createHashHistory(),
    context: { queryClient },
    defaultPreload: 'intent',
  })
}

declare module '@tanstack/react-router' {
  interface Register { router: ReturnType<typeof creaRouter> }
}
