import { Fancybox } from "@fancyapps/ui/dist/fancybox/";

// Configurazione generale Fancybox
Fancybox.bind("[data-fancybox]", {
    // Opzioni UI
    Toolbar: {
        display: {
            left: ["infobar"],
            middle: [],
            right: ["slideshow", "thumbs", "close"],
        },
    },

    // Opzioni thumbnails
    Thumbs: {
        autoStart: false,
    },

    // Animazioni
    animated: true,
    showClass: "f-fadeIn",
    hideClass: "f-fadeOut",

    // Caricamento immagini
    preload: 1,

    // Opzioni immagini
    Image: {
        zoom: true,
        click: "close",
        wheel: "zoom",
    },

    // Opzioni touch/gesture
    on: {
        ready: (fancybox) => {
            console.log(`Fancybox #${fancybox.id} is ready!`);
        },
    },
});
