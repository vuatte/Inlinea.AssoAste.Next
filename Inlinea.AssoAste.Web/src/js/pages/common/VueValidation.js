/*
 * VueValidation v.2.0
 *
 * Estensione dei validatori di default
 * 
 * Copyright (C) Astetelematiche
 *
 */
if (!window.VeeValidate || !window.Vue) {
    throw new Error("Vee validate o Vue assenti, controlla di avere importato tutto correttamente");
}

// Register the component globally.
Vue.component('ValidationProvider', VeeValidate.ValidationProvider);
Vue.component('ValidationObserver', VeeValidate.ValidationObserver);

console.log("Validazione importata correttamente");