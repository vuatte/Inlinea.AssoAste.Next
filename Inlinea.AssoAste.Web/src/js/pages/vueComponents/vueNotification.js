window.vueNotification = window["vue-notification"].default;

if (!window.Vue || !window["vue-notification"]) {
    console.log(
        "Vue notification non è stato installato, ricordati ti importare tramite script sia vue che vue-notification");
}


Vue.use(vueNotification);

console.log("vue notification installato correttamente");
