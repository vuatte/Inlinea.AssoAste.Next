<template>
    <div class="col-md-4 col-sm-6">
        <div class="agent">
            <div class="agent-content">
                <div class="agent-name">
                    <h4>{{sede.sede}}</h4>
                    <span>{{sede.indirizzo}}</span>
                </div>
                <ul class="agent-contact-details">
                    <li v-show="sede.telefono">
                        <i class="fa fa-phone"></i>{{sede.telefono}}
                    </li>
                    <li v-show="sede.orari">
                        <i class="fa fa-clock-o"></i>{{sede.orari}}
                    </li>
                </ul>
                <div class="clearfix"></div>
            </div>
        </div>
    </div>
</template>

<script>
    module.exports = {

        components: {
        },

        props: {
            sede: {
                type: Object
            },
        },

        data: function () {
            return {}
        },

        watch: {
        },

        mounted: function () {
        },

        methods: {
        }
    }
</script>

<style>
    /*serve per non mostrare degli elementi renderizzati via js durante il loro caricamento*/
    [v-cloak] {
        display: none;
    }
</style>