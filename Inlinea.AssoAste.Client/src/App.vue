<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute } from 'vue-router'
import { verificaRotta } from './router'
import { staImpersonando } from './api'
import { Expand, Fold, Goods, Lock, Message, Moon, Setting, Sunny, SwitchButton, Tickets, User, UserFilled } from '@element-plus/icons-vue'

import { useAuth } from './stores/auth'
import { scuro } from './tema'

const route = useRoute()
const auth = useAuth()

// La route corrente è stata "entrata" quando /api/me era in errore (guardia non applicata): dopo un Riprova riuscito va ricontrollata.
// router.replace sulla stessa URL non rilancia la guardia (navigazione duplicata), quindi il controllo è esplicito.
async function riprova() {
  await auth.ricarica()
  await verificaRotta()
}
const ridotto = ref(false)

const tornando = ref(false)
async function torna() {
  if (tornando.value) return
  tornando.value = true
  try { await auth.tornaAlMioUtente() } finally { tornando.value = false }
}

// Nome da mostrare: quello letto da Active Directory, altrimenti la parte dell'account dopo "DOMINIO\".
const nomeUtente = computed(() => auth.me?.nome || auth.me?.account.split('\\').pop() || '')
const iniziale = computed(() => nomeUtente.value.charAt(0).toUpperCase() || '?')
</script>

<template>
  <div v-if="auth.stato === 'nuovo'" v-loading="true" class="app" />
  <el-result v-else-if="auth.stato === 'negato'" icon="error" title="Accesso non autorizzato" sub-title="Il tuo utente non è abilitato all'uso del back-office.">
    <template #extra><el-button v-if="staImpersonando()" type="warning" :loading="tornando" @click="torna">Torna al tuo utente</el-button></template>
  </el-result>
  <el-result v-else-if="auth.stato === 'errore'" icon="warning" title="Impossibile caricare il profilo" sub-title="Verifica la connessione e riprova.">
    <template #extra><el-button type="primary" @click="riprova">Riprova</el-button><el-button v-if="staImpersonando()" type="warning" :loading="tornando" @click="torna">Torna al tuo utente</el-button></template>
  </el-result>
  <el-result
    v-else-if="auth.stato === 'disconnesso'" icon="info" title="Sei uscito dal back-office"
    sub-title="L'accesso di dominio è automatico: con «Accedi di nuovo» rientri con l'utente Windows corrente."
  >
    <template #extra><el-button type="primary" @click="auth.ricarica()">Accedi di nuovo</el-button></template>
  </el-result>
  <el-container v-else class="app">
    <el-aside :width="ridotto ? '64px' : '240px'" class="laterale">
      <div class="marchio">{{ ridotto ? 'A' : 'AssoAste' }}</div>
      <el-menu
        router :default-active="route.path" :collapse="ridotto" :collapse-transition="false"
        background-color="#111827" text-color="#9ca3af" active-text-color="#ffffff" class="menu"
      >
        <el-menu-item v-if="auth.can('richieste.visualizza')" index="/">
          <el-icon><Tickets /></el-icon><template #title>Richieste</template>
        </el-menu-item>
        <el-sub-menu v-if="auth.can('ricerche.visualizza')" index="clienti">
          <template #title><el-icon><UserFilled /></el-icon><span>Clienti</span></template>
          <el-menu-item v-if="auth.can('ricerche.visualizza')" index="/clienti/utenti-ricerche"><el-icon><User /></el-icon>Utenti con ricerche</el-menu-item>
        </el-sub-menu>
        <el-sub-menu v-if="auth.can('accessi.gestisci')" index="accessi">
          <template #title><el-icon><Lock /></el-icon><span>Accessi</span></template>
          <el-menu-item index="/accessi/utenti">Utenti</el-menu-item>
          <el-menu-item index="/accessi/ruoli">Ruoli</el-menu-item>
        </el-sub-menu>
        <el-sub-menu v-if="auth.can('email.modelli.gestisci') || auth.can('prodotti.gestisci')" index="configurazione">
          <template #title><el-icon><Setting /></el-icon><span>Configurazione</span></template>
          <el-menu-item v-if="auth.can('email.modelli.gestisci')" index="/configurazione/modelli-email"><el-icon><Message /></el-icon>Modelli email</el-menu-item>
          <el-menu-item v-if="auth.can('prodotti.gestisci')" index="/configurazione/prodotti"><el-icon><Goods /></el-icon>Prodotti</el-menu-item>
        </el-sub-menu>
      </el-menu>

      <div class="profilo" :class="{ compatto: ridotto }">
        <el-tooltip :content="nomeUtente" placement="right" :disabled="!ridotto">
          <el-avatar :size="34" class="avatar">{{ iniziale }}</el-avatar>
        </el-tooltip>
        <span v-if="!ridotto" class="nome" :title="auth.me?.account">{{ nomeUtente }}</span>
        <el-tooltip content="Esci" placement="top">
          <el-button text circle :icon="SwitchButton" aria-label="Esci" class="esci" @click="auth.esci()" />
        </el-tooltip>
      </div>
    </el-aside>

    <el-container>
      <el-header class="testata">
        <el-button text :icon="ridotto ? Expand : Fold" aria-label="Riduci o espandi il menu" @click="ridotto = !ridotto" />
        <span class="titolo-app">Back-office</span>
        <el-switch v-model="scuro" class="tema" :active-action-icon="Moon" :inactive-action-icon="Sunny" aria-label="Tema scuro" />
      </el-header>
      <el-main class="contenuto">
        <el-alert v-if="auth.impersonando" type="warning" show-icon :closable="false" class="banner">
          <template #title>
            Stai visualizzando come {{ nomeUtente }}. Le azioni che esegui risultano fatte da questo utente (sono registrate a tuo nome nel log).
            <el-button size="small" type="warning" :loading="tornando" class="torna" @click="torna">Torna al tuo utente</el-button>
          </template>
        </el-alert>
        <RouterView />
      </el-main>
    </el-container>
  </el-container>
</template>

<style scoped>
.app { min-height: 100vh; }
.laterale { background: #111827; transition: width 0.2s; overflow-x: hidden; display: flex; flex-direction: column; }
.marchio { height: 60px; flex: none; display: flex; align-items: center; justify-content: center; color: #fff; font-weight: 600; font-size: 1.15rem; border-bottom: 1px solid #1f2937; }
.menu { border-right: 0; flex: 1; overflow-y: auto; }
/* voce attiva evidenziata; l'item attivo di Element Plus colora solo il testo */
.menu :deep(.el-menu-item.is-active) { background: #1f2937 !important; border-left: 3px solid var(--el-color-primary); }
.menu :deep(.el-menu-item:hover), .menu :deep(.el-sub-menu__title:hover) { background: #1f2937 !important; color: #fff; }
.profilo { flex: none; display: flex; align-items: center; gap: 0.6rem; padding: 0.75rem 1rem; border-top: 1px solid #1f2937; }
.profilo.compatto { flex-direction: column; padding: 0.75rem 0; }
.avatar { background: var(--el-color-primary); color: #fff; font-weight: 600; }
.nome { flex: 1; min-width: 0; color: #e5e7eb; font-size: 0.9rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.esci { color: #9ca3af; }
.esci:hover { color: #fff; }
.testata { display: flex; align-items: center; gap: 0.75rem; background: var(--el-bg-color); border-bottom: 1px solid var(--el-border-color-light); }
.titolo-app { color: var(--el-text-color-regular); }
.tema { margin-left: auto; }
.contenuto { padding: 1.5rem; }
.banner { margin-bottom: 1rem; }
.torna { margin-left: 0.75rem; }
</style>
