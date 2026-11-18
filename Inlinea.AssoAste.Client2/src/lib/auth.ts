import { queryOptions, useQuery, type QueryClient } from '@tanstack/react-query'
import type { AnyRouter } from '@tanstack/react-router'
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

/** Dopo impersonificazione o ritorno al proprio utente i permessi sono altri: si butta la cache e si riparte dalla home (le guardie rivalutano). */
export async function dopoCambioUtente(queryClient: QueryClient, router: AnyRouter) {
  queryClient.clear()
  await router.navigate({ to: '/' })
  await router.invalidate()
}
