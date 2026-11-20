import { queryOptions, useQuery, type QueryClient } from '@tanstack/react-query'
import { redirect, type AnyRouter } from '@tanstack/react-router'
import { api, type Me } from '@/api'

/** Profilo dell'utente (/api/me): caricato una volta per sessione, ricaricato solo dopo un cambio di token. */
export const meQuery = queryOptions({
  queryKey: ['me'],
  queryFn: () => api<Me>('/api/me'),
  staleTime: Infinity,
  retry: false, // 403 = utente non abilitato, errore di rete = pulsante "Riprova": niente tentativi automatici
})

export const puo = (me: Me | undefined | null, permesso: string) => !!me?.permessi.includes(permesso)

/** `can(permesso)` del profilo corrente (false finché il profilo non è caricato). */
export function usePermessi() {
  const { data } = useQuery(meQuery)
  return (permesso: string) => puo(data, permesso)
}

/** Guardia di route: senza il permesso si va su /accesso-negato. Se /api/me è negato o in errore non reindirizza: il layout mostra il messaggio. */
export const richiede = (permesso: string) => async ({ context }: { context: { queryClient: QueryClient } }) => {
  const me = await context.queryClient.ensureQueryData(meQuery).catch(() => null)
  if (me && !puo(me, permesso)) throw redirect({ to: '/accesso-negato' })
}

/** Home (/): senza richieste.visualizza ma con ricerche.visualizza si va su "Utenti con ricerche" (la destinazione ha il suo permesso: nessun loop). */
export async function guardiaHome({ context }: { context: { queryClient: QueryClient } }) {
  const me = await context.queryClient.ensureQueryData(meQuery).catch(() => null)
  if (me && !puo(me, 'richieste.visualizza') && puo(me, 'ricerche.visualizza')) throw redirect({ to: '/clienti/utenti-ricerche' })
  await richiede('richieste.visualizza')({ context })
}

/** Dopo impersonificazione o ritorno al proprio utente i permessi sono altri: si butta la cache e si riparte dalla home (le guardie rivalutano). */
export async function dopoCambioUtente(queryClient: QueryClient, router: AnyRouter) {
  // reset, non clear: clear() stacca le query dai componenti montati (il layout non si ridisegna e resta col profilo vecchio, senza banner)
  await queryClient.resetQueries()
  await router.navigate({ to: '/' })
  await router.invalidate()
}
