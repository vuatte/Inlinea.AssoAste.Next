'use strict';

Vue.component('vue-convegno', {
    template:
        `<div class="item col-md-4 col-sm-6 col-xs-12">
            <div class="thumbnail">
               <!--<img :src=\"urlsitoag+'/Convegni/GetImmagineWeb?idConvegno='+item.id\" alt="''" />-->
               <img :src=urlImmagine alt="''" />
               <div class="caption">
                   <h2 class="subtitle">{{item.titolo}}</h2>
                   <p><span>{{item.luogo}}</span></p>
                   <p><span class="data" v-for="(i,index) in item.dateConvegno" :key="i.id"><span v-if="index>0"> - </span>{{i.data|dateonly}}</span></p>
               </div>
               <div class="captionButton">
                   <hr />
                   <a :href=urlLocandina class="btn btn-primary btn-block">Scarica locandina</a>
                   <a v-if="inprogram && iscrizioneammessa" href="#" class="btn btn-primary btn-block" @click="iscrizione">Iscriviti</a>
               </div>
            </div>
         </div>`
    , props: {
        item: {
            type: Object,
            required: true
        },
        inprogram: {
            type: Boolean,
            required: true
        },
        urlsitoag: {
            type: String,
            required: false
        },
        iscrizioneammessa: {
            type: String,
            required: true
        }
    },
    data: function () {
        return {};
    },
    mounted: function () {
        //Ordina le date
        this.item.dateConvegno = this.item.dateConvegno.sort(this.sortDate);
    },
    methods: {
        iscrizione: function (e) {
            if (e) e.preventDefault();
            this.$emit('iscrizione', this.item.id);
            return false;
        },
        sortDate: function (a, b) {
            if (a.data > b.data) return 1;
            else if (a.data < b.data) return -1;
            return 0;
        }
    },
    computed: {
        urlImmagine: function () {
            //return this.urlsitoag + '/Convegni/GetImmagineWeb?idConvegno=' + this.item.id;
            return this.urlsitoag + 'formazione/getimageformazione?idconvegno=' + this.item.id;
        },
        urlLocandina: function () {
            //return this.urlsitoag + '/Convegni/GetLocandina?idConvegno=' + this.item.id;
            return this.urlsitoag + 'formazione/getlocandina?idconvegno=' + this.item.id;
        }
    }
});
