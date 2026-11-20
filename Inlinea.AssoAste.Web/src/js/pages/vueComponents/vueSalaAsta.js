'use strict';

Vue.component('vue-salaaste', {
    template:
        //`
        //<div class='item col-md-3 col-sm-6 col-xs-12'>
        //   <div class='thumbnail'>
        //      <img :src="'/saleasta/'+ item.Foto" alt="" />
        //      <div class="caption">
        //         <h2 class="subtitle">
        //            <strong>{{ item.Descrizione }}</strong>
        //         </h2>
        //         <p>
        //            <span v-if="item.Attiva" v-html="item.Indirizzo"></span>
        //         </p>
        //      </div>  
        //      <a v-if="item.Attiva" class="btn btn-block btn-primary" :href="item.Url" target="_blank">Accedi</a>
        //      <a v-else class="btn btn-block btn-primary disabled" href="#">Di prossima attivazione</a>
        //   </div>
        //</div>
        //`,
        "\n<div class='item col-md-3 col-sm-6 col-xs-12'>\n<div class='thumbnail'>\n<img :src=\"baseurl+'/'+ item.Foto\" alt=\"\" />\n<div class=\"caption\">\n<h2 class=\"subtitle\">\n{{ item.Descrizione }}</h2>\n<p><span v-if=\"item.Attiva\" v-html=\"item.Indirizzo\"></span>\n\n</p>\n</div>\n<a v-if=\"item.Attiva\" class=\"btn btn-block btn-primary\" :href=\"item.Url\" target=\"_blank\">Accedi</a>\n<a v-else class=\"btn btn-block btn-primary disabled\" href=\"#\">Di prossima attivazione</a>\n</div>\n</div>\n",
    props: ['item', 'baseurl'],
    data: function () {
        return {
        };
    }
});



