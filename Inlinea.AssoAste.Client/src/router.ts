import { createRouter, createWebHashHistory } from 'vue-router'
import { useAuth } from './stores/auth'

declare module 'vue-router' {
  interface RouteMeta { permesso?: string }
}

// Hash history: su IIS non serve nessuna regola di rewrite per le route della SPA.
const router = createRouter({
  history: createWebHashHistory(),
  routes: [
    { path: '/', name: 'richieste', component: () => import('./views/RichiesteView.vue'), meta: { permesso: 'richieste.visualizza' } },
    { path: '/clienti/utenti-ricerche', name: 'utenti-ricerche', component: () => import('./views/clienti/UtentiRicercheView.vue'), meta: { permesso: 'ricerche.visualizza' } },
    { path: '/richieste/:id', name: 'richiesta', component: () => import('./views/RichiestaView.vue'), props: true, meta: { permesso: 'richieste.visualizza' } },
    { path: '/clienti/:id', name: 'cliente', component: () => import('./views/clienti/ClienteView.vue'), props: true, meta: { permesso: 'clienti.visualizza' } },
    { path: '/accessi/utenti', name: 'accessi-utenti', component: () => import('./views/accessi/UtentiAccessiView.vue'), meta: { permesso: 'accessi.gestisci' } },
    { path: '/accessi/ruoli', name: 'accessi-ruoli', component: () => import('./views/accessi/RuoliView.vue'), meta: { permesso: 'accessi.gestisci' } },
    { path: '/configurazione/modelli-email', name: 'modelli-email', component: () => import('./views/configurazione/ModelliEmailView.vue'), meta: { permesso: 'email.modelli.gestisci' } },
    { path: '/configurazione/modelli-email/:codice', name: 'modello-email', component: () => import('./views/configurazione/ModelloEmailView.vue'), props: true, meta: { permesso: 'email.modelli.gestisci' } },
    { path: '/configurazione/prodotti', name: 'prodotti', component: () => import('./views/configurazione/ProdottiView.vue'), meta: { permesso: 'prodotti.gestisci' } },
    { path: '/accesso-negato', name: 'accesso-negato', component: () => import('./views/AccessoNegatoView.vue') },
  ],
})

router.beforeEach(async (to) => {
  const auth = useAuth()
  await auth.carica()
  // se /api/me è negato o in errore, App.vue mostra il messaggio al posto del layout: qui non si reindirizza
  if (auth.stato !== 'caricato') return true
  const p = to.meta.permesso
  if (p && !auth.can(p)) {
    // home senza permesso: prima pagina consentita (il nome di destinazione ha sempre il permesso, quindi nessun loop)
    if (to.name === 'richieste' && auth.can('ricerche.visualizza')) return { name: 'utenti-ricerche' }
    return { name: 'accesso-negato' }
  }
  return true
})

/** Se la route corrente richiede un permesso che l'utente non ha (più), va a 'accesso-negato' (che non ha permesso: nessun loop). */
export async function verificaRotta() {
  const auth = useAuth()
  const p = router.currentRoute.value.meta.permesso
  if (auth.stato === 'caricato' && p && !auth.can(p)) await router.replace({ name: 'accesso-negato' })
}

export default router
