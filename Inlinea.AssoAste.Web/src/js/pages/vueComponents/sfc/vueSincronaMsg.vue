<template>
    <div :style="{color:color,'font-weight':fontweight}">
        <slot>
        </slot>
        <div>
           <img :src="src" />
        </div>        
    </div>
</template>

<script>
    module.exports = {
        data: function () {
            return {
                src: "/images/wait2.gif"
            }
        },
        props: {
            color: {
                required: false
            },
            fontweight: {
                required: false
            },
        },
        computed: {},
        filters: {},
        methods: {},
        mounted: function () { },
    }
</script>

<style>
    /*serve per non mostrare degli elementi renderizzati via js durante il loro caricamento*/
    [v-cloak] {
        /*display: none;*/
    }
</style>