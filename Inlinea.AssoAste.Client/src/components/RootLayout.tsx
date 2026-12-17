import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, Outlet, useLocation, useRouter } from '@tanstack/react-router'
import { FileText, LoaderCircle, LogOut, Mail, Moon, Package, Search, Settings, ShieldCheck, Sun, Ticket, Users } from 'lucide-react'
import { ApiError, logout, staImpersonando, terminaImpersonificazione } from '@/api'
import { dopoCambioUtente, meQuery, puo } from '@/lib/auth'
import { impostaTema, useTema } from '@/lib/tema'
import logo from '@/assets/logo-assoaste-white.png'
import { Messaggio } from '@/components/Messaggio'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Avatar, AvatarFallback } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Switch } from '@/components/ui/switch'
import {
  Sidebar, SidebarContent, SidebarFooter, SidebarGroup, SidebarGroupLabel, SidebarHeader, SidebarInset,
  SidebarMenu, SidebarMenuButton, SidebarMenuItem, SidebarProvider, SidebarTrigger,
} from '@/components/ui/sidebar'

export function RootLayout() {
  const queryClient = useQueryClient()
  const router = useRouter()
  // disconnesso = l'utente ha premuto "Esci": niente login automatico finché non chiede di rientrare
  const [disconnesso, setDisconnesso] = useState(false)
  const me = useQuery({ ...meQuery, enabled: !disconnesso })
  const [tornando, setTornando] = useState(false)

  async function torna() {
    if (tornando) return
    setTornando(true)
    try {
      terminaImpersonificazione()
      await dopoCambioUtente(queryClient, router)
    } finally { setTornando(false) }
  }

  // Le route entrate mentre /api/me era in errore non hanno passato la guardia: dopo il Riprova vanno rivalutate.
  async function riprova() {
    await queryClient.resetQueries({ queryKey: meQuery.queryKey })
    await router.invalidate()
  }

  function esci() {
    setDisconnesso(true)
    logout()
    queryClient.clear()
  }

  const tornaButton = staImpersonando() && <Button variant="outline" disabled={tornando} onClick={torna}>Torna al tuo utente</Button>

  if (disconnesso)
    return (
      <Messaggio titolo="Sei uscito dal back-office" testo="L'accesso di dominio è automatico: con «Accedi di nuovo» rientri con l'utente Windows corrente.">
        <Button onClick={() => setDisconnesso(false)}>Accedi di nuovo</Button>
      </Messaggio>
    )
  if (me.isPending)
    return <div className="flex min-h-screen items-center justify-center"><LoaderCircle className="size-6 animate-spin text-muted-foreground" aria-label="Caricamento" /></div>
  if (me.isError)
    return me.error instanceof ApiError && me.error.status === 403
      ? <Messaggio titolo="Accesso non autorizzato" testo="Il tuo utente non è abilitato all'uso del back-office.">{tornaButton}</Messaggio>
      : (
        <Messaggio titolo="Impossibile caricare il profilo" testo="Verifica la connessione e riprova.">
          <Button onClick={riprova}>Riprova</Button>{tornaButton}
        </Messaggio>
      )

  const profilo = me.data
  // Nome da mostrare: quello letto da Active Directory, altrimenti la parte dell'account dopo "DOMINIO\".
  const nome = profilo.nome || profilo.account.split('\\').pop() || ''

  return (
    <SidebarProvider>
      <Sidebar collapsible="icon">
        <SidebarHeader className="h-14 justify-center border-b bg-[#282a3c] px-4 group-data-[collapsible=icon]:px-2">
          <Link to="/" aria-label="AssoAste - Richieste" className="flex items-center group-data-[collapsible=icon]:justify-center">
            {/* Menu ridotto: dello stesso logo si vedono solo gli anelli (parte sinistra). */}
            <img src={logo} alt="AssoAste" className="h-7 w-auto group-data-[collapsible=icon]:h-5 group-data-[collapsible=icon]:w-[30px] group-data-[collapsible=icon]:object-cover group-data-[collapsible=icon]:object-left" />
          </Link>
        </SidebarHeader>
        <SidebarContent>
          <SidebarGroup>
            <SidebarMenu>
              {puo(profilo, 'richieste.visualizza') && (
                <VoceMenu to="/" icona={<Ticket />} etichetta="Richieste" attiva={p => p === '/' || p.startsWith('/richieste')} />
              )}
            </SidebarMenu>
          </SidebarGroup>
          {puo(profilo, 'ricerche.visualizza') && (
            <SidebarGroup>
              <SidebarGroupLabel>Clienti</SidebarGroupLabel>
              <SidebarMenu>
                <VoceMenu to="/clienti/utenti-ricerche" icona={<Search />} etichetta="Utenti registrati" />
              </SidebarMenu>
            </SidebarGroup>
          )}
          {puo(profilo, 'accessi.gestisci') && (
            <SidebarGroup>
              <SidebarGroupLabel>Accessi</SidebarGroupLabel>
              <SidebarMenu>
                <VoceMenu to="/accessi/utenti" icona={<Users />} etichetta="Utenti" />
                <VoceMenu to="/accessi/ruoli" icona={<ShieldCheck />} etichetta="Ruoli" />
              </SidebarMenu>
            </SidebarGroup>
          )}
          {(puo(profilo, 'email.modelli.gestisci') || puo(profilo, 'prodotti.gestisci') || puo(profilo, 'notifiche.destinatari.gestisci') || puo(profilo, 'impostazioni.gestisci')) && (
            <SidebarGroup>
              <SidebarGroupLabel>Configurazione</SidebarGroupLabel>
              <SidebarMenu>
                {puo(profilo, 'email.modelli.gestisci') && <VoceMenu to="/configurazione/modelli-email" icona={<Mail />} etichetta="Modelli email" />}
                {puo(profilo, 'email.modelli.gestisci') && <VoceMenu to="/configurazione/modello-contratto" icona={<FileText />} etichetta="Modello contratto" />}
                {puo(profilo, 'prodotti.gestisci') && <VoceMenu to="/configurazione/prodotti" icona={<Package />} etichetta="Prodotti" />}
                {puo(profilo, 'notifiche.destinatari.gestisci') && <VoceMenu to="/configurazione/destinatari-staff" icona={<Mail />} etichetta="Destinatari staff" />}
                {puo(profilo, 'impostazioni.gestisci') && <VoceMenu to="/configurazione/impostazioni" icona={<Settings />} etichetta="Impostazioni" />}
              </SidebarMenu>
            </SidebarGroup>
          )}
        </SidebarContent>
        <SidebarFooter className="border-t">
          <div className="flex items-center gap-2 group-data-[collapsible=icon]:flex-col">
            <Avatar className="size-8"><AvatarFallback>{nome.charAt(0).toUpperCase() || '?'}</AvatarFallback></Avatar>
            <span className="min-w-0 flex-1 truncate text-sm group-data-[collapsible=icon]:hidden" title={profilo.account}>{nome}</span>
            <Button variant="ghost" size="icon" aria-label="Esci" title="Esci" onClick={esci}><LogOut /></Button>
          </div>
        </SidebarFooter>
      </Sidebar>

      {/* min-w-0: senza, le tabelle larghe allargano la pagina invece di scorrere nel loro contenitore */}
      <SidebarInset className="min-w-0">
        <header className="flex h-14 items-center gap-3 border-b bg-card px-4">
          <SidebarTrigger aria-label="Riduci o espandi il menu" />
          <span className="text-muted-foreground">Back-office</span>
          <InterruttoreTema />
        </header>
        <div className="p-6">
          {profilo.impersonatoDa && (
            <Alert className="mb-4 border-amber-500/50 text-amber-900 dark:text-amber-200">
              <AlertDescription className="flex flex-wrap items-center gap-3 text-inherit">
                Stai visualizzando come {nome}. Le azioni che esegui risultano fatte da questo utente (sono registrate a tuo nome nel log).
                <Button size="sm" variant="outline" disabled={tornando} onClick={torna}>Torna al tuo utente</Button>
              </AlertDescription>
            </Alert>
          )}
          <Outlet />
        </div>
      </SidebarInset>
    </SidebarProvider>
  )
}

type Destinazione = '/' | '/clienti/utenti-ricerche' | '/accessi/utenti' | '/accessi/ruoli' | '/configurazione/modelli-email' | '/configurazione/modello-contratto' | '/configurazione/prodotti' | '/configurazione/destinatari-staff' | '/configurazione/impostazioni'

/** Voce attiva: per default la pagina e le sue sotto-pagine (es. un modello email dentro "Modelli email"). */
function VoceMenu({ to, icona, etichetta, attiva = p => p.startsWith(to) }: { to: Destinazione; icona: React.ReactNode; etichetta: string; attiva?: (path: string) => boolean }) {
  const { pathname } = useLocation()
  return (
    <SidebarMenuItem>
      <SidebarMenuButton render={<Link to={to} />} isActive={attiva(pathname)} tooltip={etichetta}>
        {icona}<span>{etichetta}</span>
      </SidebarMenuButton>
    </SidebarMenuItem>
  )
}

function InterruttoreTema() {
  const scuro = useTema() === 'dark'
  return (
    <label className="ml-auto flex items-center gap-2 text-muted-foreground">
      {scuro ? <Moon className="size-4" /> : <Sun className="size-4" />}
      <Switch checked={scuro} onCheckedChange={v => impostaTema(v ? 'dark' : 'light')} aria-label="Tema scuro" />
    </label>
  )
}
