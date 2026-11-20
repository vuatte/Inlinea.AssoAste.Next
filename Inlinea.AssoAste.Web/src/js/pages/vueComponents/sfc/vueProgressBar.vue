<template>
    <div>
        <div :class="{barProgress:progress!=0}"
             :style="{width: widthBar, color: colorBar, backgroundColor: bckColorbar}">
            {{ tempo }}
        </div>
    </div>
</template>

<script>
    module.exports = {
        data: function () {
            return {}
        },
        props: {
            progress: {
                type: Number,
                required: true
            },
            durata: {
                type: Number,
                required: true
            },
            temposcaduto: {
                type: Boolean,
                required: true
            },
        },
        computed: {
            tempo: function () {
                //return this.progress === 0 || this.temposcaduto ? "TEMPO SCADUTO" : this.$options.filters.mmss(this.progress);
                return this.temposcaduto ? "TEMPO SCADUTO" : this.$options.filters.mmss(this.progress);
            },
            widthBar: function () {
                return (this.progress === 0 || this.temposcaduto ? 100 : this.Avanzamento()).toString() + '%';
            },
            colorBar: function () {
                //return this.progress === 0 || this.temposcaduto ? 'white' : this.Avanzamento() > 50 ? 'white' : 'black';
                return this.temposcaduto ? 'white' : this.Avanzamento() > 50 ? 'white' : 'black';
            },
            bckColorbar: function () {
                //return this.progress === 0 || this.temposcaduto ? 'red' : this.Avanzamento() > 50 ? 'green' : '#fbc121';
                return this.temposcaduto ? 'red' : this.Avanzamento() > 50 ? 'green' : this.Avanzamento() > 0 ? '#fbc121' : '';
            }
        },
        filters: {
            mmss: function (n) {
                return (n < 0 ? 0 : n).toMSS();
            }
        },
        methods: {
            Avanzamento: function () {
                return (100 / this.durata) * this.progress;
            }
        },
        mounted: function () { },
    }
</script>

<style>
    /*serve per non mostrare degli elementi renderizzati via js durante il loro caricamento*/
    [v-cloak] {
        display: none;
    }
</style>
