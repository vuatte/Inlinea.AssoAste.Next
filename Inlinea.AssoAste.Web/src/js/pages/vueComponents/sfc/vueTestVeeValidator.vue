<template>
    <div style="margin: 5px">
        <validation-observer ref="all" v-slot="allvalidation">

            <validation-provider name="utente" rules="required" v-slot="validation">
                <select id="Partecipante" ref="partecipante" v-model="selected" 
                        name="selectPartecipanti" style="width:550px;">
                    <option value="" disabled selected>Selezionare un offerente</option>
                    <option value="1"> Utente 1</option>
                    <option value="2"> Utente 2</option>
                </select>
                <span style="margin-right:5px" class="red" 
                      v-show="validation.errors.length > 0"><b>*</b></span>
            </validation-provider>

            <div>

                <validation-provider name="importo" ref="importo" rules="required" v-slot="validation" class="left">
                    <input class="form-control" placeholder="Importo*" v-model="importo" @keydown="onlyNumber" 
                           style="width: 110px" />
                    <!--<span style="margin-right:5px" class="red">{{ validation.errors[0] }}</span>-->
                </validation-provider>

                <span class="left"><b>,</b></span>

                <validation-provider name="importodecimale" ref="importodecimale" rules="required" 
                                     v-slot="validation" class="left">
                    <input class="form-control" placeholder="Importo*" v-model="importoDecimale" @keydown="onlyNumber" style="width: 110px" />
                    <!--<span style="margin-right:5px" class="red">{{ validation.errors[0] }}</span>-->
                </validation-provider>

                <validation-provider name="importocompleto" ref="importocompleto" rules="rangeofferta" 
                                     v-slot="validation" class="left">
                    <input id="importoCompleto" v-model="importoCompleto" readonly="readonly" />
                    <span style="margin-right:5px" class="red">{{ validation.errors[0] }}</span>
                </validation-provider>

            </div>

            <div class="clearer"></div>

            <!--Si mostra se la verifica non è OK Disabilitato se la verifica è OK o se ci sono errori-->
            <input id="Verifica" @click="verifica" type="submit" value="Verifica" v-show="!verificaOK"
                   :disabled="verificaOK || allvalidation.invalid" />

            <!--Disabilitato se la verifica è non è OK-->
            <input id="Annulla" @click="modifica" type="submit" value="Modifica" :disabled="!verificaOK" />

            <!--Si mostra se la verifica è non ci sono errori-->
            <input id="Conferma" @click="conferma" type="submit" value="Conferma" v-show="verificaOK && !allvalidation.invalid"
                   :class="{buttongreen:true}" />
            
            <input id="Rinuncia" @click="annulla" type="submit" value="Annulla" />

        </validation-observer>
    </div>
</template>

<script>
    module.exports = {
        data: function () {
            return {
                selected: '',
                importo: '',
                importoDecimale: '00',
                verificaOK: false
            }
        },
        props: {
            valuetest: {
                type: String,
                required: true
            },
            rangevalori: {
                type: Object,
                required: true
            },
        },
        mounted: function () {
            //
            this.importo = '';// this.valuetest;
            this.$nextTick(function () {
                //this.$refs.importo.validate().then(function (validSuccess) {});
                //this.$refs.all.validate().then(success => {});
            });
        },
        watch: {
            importo: function (newValue) {
                var $this = this;
                var result = newValue.replace(/\D/g, "")
                    .replace(/\B(?=(\d{3})+(?!\d))/g, ".");
                Vue.nextTick(function () { $this.importo = result; });
            }
        },
        computed: {
            importoCompleto: function () {

                if (!this.importo) return 0;

                this.$nextTick(function () {
                    this.$refs.importocompleto.validate().then(function (validSuccess) { });
                });

                return Number(this.importo.replace(/\./g, '')) + Number(this.importoDecimale) / 100;
            }
        },
        methods: {
            onlyNumber: function (evt) {
                evt = evt || window.event;
                var charCode = evt.which || evt.keyCode;

                var inputNumber = (charCode > 47 && charCode < 58) || (charCode > 95 && charCode < 106) || charCode === 8 || charCode === 46 || charCode === 37 || charCode === 39;

                if (!inputNumber) {
                    evt.preventDefault();
                } else {
                    return true;
                }
                return true;
            },
            verifica: function (e) {
                e.preventDefault();
                this.verificaOK = true;
                return false;
            },
            modifica: function (e) {
                
                e.preventDefault();
                this.verificaOK = false;
                return false;
            },
            conferma: function (e) {
                this.$emit('validatetest', { valore: this.importoCompleto });
                return false;
            },            
            annulla: function (e) {
                e.preventDefault();
                //this.$validator.reset();
                this.$refs.all.reset();

                this.$emit('offerta', { importo: this.importoCompleto, pin: '' });

                this.verificaOK = false;
                return false;
            },
        }
    }
</script>

<style>
    /*serve per non mostrare degli elementi renderizzati via js durante il loro caricamento*/
    [v-cloak] {
        display: none;
    }

    .buttongreen {
        background: green !important;
        color: white !important;
    }

    input[type="submit"]:disabled, button:disabled {
        background: #CCC;
        border: none;
        color: #888;
        cursor: default;
    }

    .left {
        float: left;
    }

    .clearer {
        clear: both;
    }
</style>