<template>

    <div style="margin: 5px">
        <validation-observer ref="all" v-slot="allvalidation">

            <!--UTENTE-->
            <div style="padding-top:10px">
                <validation-provider name="utente" rules="required" v-slot="validation">
                    <div>
                        <span style="margin-right: 5px; display: inline-block; float: left;">Offerenti</span>
                        <select id="Partecipante" ref="partecipante" v-model="selected" style="width: 550px; float: left;"
                                name="selectPartecipanti" style="width:550px;">
                            <option value="" disabled selected>Selezionare un offerente</option>
                            <option v-for="u in utenti" v-bind:value="u.pin">
                                {{ u.Alias + ' (' + u.Nome + ')'}}
                            </option>
                        </select>
                        <span style="padding-left: 15px; float: left;" class="red" v-show="validation.errors.length > 0"><b>*</b></span>
                    </div>
                </validation-provider>
            </div>

            <div class="clearer"></div>

            <div style="padding-top:10px">
                <!--IMPORTO (PARTE INTERA)-->
                <!--<validation-provider name="importo" ref="importo" rules="required" v-slot="validation" class="left">-->
                    <span style="margin-right: 5px;display: inline-block;">Importo</span><b>€</b>
                    <input style="width: 110px" id="Importo" @keydown="onlyNumber" ref="importo"
                           type="text" maxlength="13" v-model="importo" name="importo"
                           :disabled="verificaOK" />
                <!--</validation-provider>-->
                <span class="left"><b>,</b></span>
                <!--IMPORTO (PARTE DECIMALE)-->
                <!--<validation-provider name="importodecimale" ref="importodecimale" rules="required" v-slot="validation" class="left">-->
                    <input style="width: 25px" id="ImportoDecimale" @keydown="onlyNumber" type="text"
                           v-model="importoDecimale" maxlength="2" name="importoDecimale"
                           :disabled="verificaOK || !offerteConDecimali" />
                <!--</validation-provider>-->

                <validation-provider name="importocompleto" ref="importocompleto" rules="rangeofferta" v-slot="validation" class="left">
                    <input style="display: none" id="importoCompleto" type="text" v-model="importoCompleto"
                           name="importoCompleto" ref="importoCompleto" />

                    <input id="Verifica" @click="verifica" type="submit" value="Verifica" v-show="!verificaOK" :disabled="verificaOK || allvalidation.invalid" />
                    <input id="Annulla" @click="modifica" type="submit" value="Modifica" :disabled="!verificaOK" />
                    <input id="Conferma" @click="conferma" type="submit" value="Conferma" :class="{buttongreen:true}" v-show="verificaOK && !allvalidation.invalid" />
                    <input id="Rinuncia" @click="annulla" type="submit" value="Annulla" />

                    <br />
                    <span style="font-size: 13px;">E' possibile inserire solo caratteri numerici </span>
                    <br />
                    <span style="margin-right:5px" class="red">{{ validation.errors[0] }}</span>
                </validation-provider>

                <span v-show="showBannerRialzoEccessivo" class='span-bold rosso'>
                    <br /><b>Attenzione! Stai rilanciando oltre il 50% del prezzo corrente</b>
                </span>
            </div>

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
                verificaOK: false,
                offertaCorrente: this.offerta, //importo dal componente padre il valore di offerta { min: , max:  };
                valoriRialzo: this.rialzo
            }
        },
        props: {
            incorso: {
                type: Boolean,
                required: true
            },
            utenti: {
                type: Array,
                required: true
            },
            offerta: {
                type: Object,
                required: true
            },
            rialzo: {
                type: Object,
                required: true
            },
            offerteConDecimali: {
                type: Boolean,
                required: true
            },
        },
        mounted: function () {
            this.$nextTick(function () {
                //this.$refs.importo.focus();
                //this.$refs.partecipante.focus();
            });
        },
        watch: {
            importo: function (newValue) {
                /* Così non IE complient ...
                 const result = newValue.replace(/\D/g, "")
                    .replace(/\B(?=(\d{3})+(?!\d))/g, ".");
                 Vue.nextTick(() => this.importo = result);*/
                var $this = this;
                var result = newValue.replace(/\D/g, "")
                    .replace(/\B(?=(\d{3})+(?!\d))/g, ".");
                Vue.nextTick(function () { $this.importo = result; });
            }
        },
        computed: {
            filtroBetween: function () {
                var filtro = 'required|';
                filtro += this.valoriRialzo.max !== 0 ? 'between:' + this.offertaCorrente.min + ',' + this.offertaCorrente.max : 'min_value:' + this.offertaCorrente.min;
                return filtro;
            },
            showBannerRialzoEccessivo: function () {
                //se il rialzo è diverso da 0 non devo mostrarlo mai
                if (this.rialzo.max) return false;

                try {
                    return parseFloat(this.importoCompleto) > this.offertaCorrente.min * 1.5;
                } catch (ex) {
                    console.log(ex);
                    return false;
                }
            },
            importoCompleto: function () {

                if (!this.importo) return 0;

                this.$nextTick(function () {
                    this.$refs.importocompleto.validate().then(function (validSuccess) {});
                });

                return Number(this.importo.replace(/\./g, '')) + Number(this.importoDecimale) / 100;
            }
        },
        methods: {
            testoAnnulla: function () {
                return this.verificaOK ? 'Modifica' : 'Rinuncia';
            },
            verifica: function (e) {
                e.preventDefault();
                this.$refs.all.validate().then(success => {
                    this.verificaOK = success;
                }).bind(this);
                return false;
            },
            conferma: function (e) {
                e.preventDefault();
                this.verificaOK = false;
                this.$emit('offerta', { importo: this.importoCompleto, pin: this.selected });
                return false;
            },
            modifica: function (e) {
                e.preventDefault();
                this.verificaOK = false;
                return false;
            },
            annulla: function (e) {
                e.preventDefault();
                this.$refs.all.reset();
                this.$emit('offerta', { importo: this.importoCompleto, pin: '' });
                this.verificaOK = false;
                return false;
            },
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
            }
        }
    }
</script>

<style>
    /*serve per non mostrare degli elementi renderizzati via js durante il loro caricamento*/
    [v-cloak] {
        display: none;
    }

    .clearer {
        clear: both;
    }
</style>
