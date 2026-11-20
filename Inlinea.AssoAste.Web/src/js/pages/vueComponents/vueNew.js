'use strict';

Vue.component('vue-new', {
    template:
        //`<div class="item col-md-3 col-sm-6 col-xs-12" >
        //    <div class="thumbnail">
        //        <img :src="'https://www.astegiudiziarie.it/News/GetImageNews?idNews='+item.Id" alt="" />
        //        <p>{{item.urlImage}}</p>
        //        <div class="caption">
        //            <h2 class="subtitle">{{item.Titolo}}</h2>
        //            <p><span v-html="item.Abstract"></span></p>
        //        </div>
        //        <a class="btn btn-block btn-primary" href="#" v-on:click.enter.prevent="readNews($event);">Continua a leggere</a>
        //    </div>
        //</div>`,
        "<div class=\"item col-md-3 col-sm-6 col-xs-12\">\n<div class=\"thumbnail\">\n<img :src=\"'https://www.astegiudiziarie.it/News/GetImageNews?idNews='+item.Id\" alt=\"\" />\n<p>{{item.urlImage}}</p>\n<div class=\"caption\">\n<h2 class=\"subtitle\">{{item.Titolo}}</h2>\n<p><span v-html=\"item.Abstract\"></span></p>\n</div>\n<a class=\"btn btn-block btn-primary\" href=\"#\" v-on:click.enter.prevent=\"readNews($event);\">Continua a leggere</a>\n</div>\n</div>"
    , props: {
        item: {
            type: Object,
            required: true
        }
    },
    data: function () {
        return {};
    },
    methods: {
        readNews: function (e) {
            e.preventDefault();
            //alert(this.item.Id);
            this.$emit('leggi', { id: this.item.Id });
        }
    },
    computed: {
    }
});