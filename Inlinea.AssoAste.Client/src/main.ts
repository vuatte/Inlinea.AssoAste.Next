import { createApp } from 'vue'
import { createPinia } from 'pinia'
// shortcut: import completo di Element Plus (bundle più grande); upgrade con unplugin-vue-components se il peso diventa un problema.
import ElementPlus from 'element-plus'
import it from 'element-plus/es/locale/lang/it'
import 'element-plus/dist/index.css'
import 'element-plus/theme-chalk/dark/css-vars.css'
import './style.css'
import App from './App.vue'
import router from './router'
import { avviaTema } from './tema'

avviaTema()

createApp(App)
  .use(createPinia())
  .use(router)
  .use(ElementPlus, { locale: it })
  .mount('#app')
