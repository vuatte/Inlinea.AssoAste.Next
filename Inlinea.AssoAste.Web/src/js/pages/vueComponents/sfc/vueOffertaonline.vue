<template>

    <div style="margin: 5px">
        <validation-observer ref="all" v-slot="allvalidation">

            <span style="margin-right:5px">Importo</span><b>€</b>

            <!--IMPORTO (PARTE INTERA)-->
            <input style="width: 110px;" @keydown="onlyNumber" id="Importo" name="importo" maxlength="13" type="text"
                   v-model="importo" :disabled="verificaOK" />
            <b>,</b>
            <!--IMPORTO (PARTE DECIMALE)-->
            <input style="width: 25px" id="ImportoDecimale" @keydown="onlyNumber" type="text" v-model="importoDecimale" maxlength="2"
                   name="importoDecimale" :disabled="verificaOK || !offerteConDecimali" />

            <validation-provider name="importocompleto" ref="importocompleto" rules="rangeofferta" v-slot="validation" class="left">
                <input style="display: none" id="importoCompleto" type="text" v-model="importoCompleto"
                       name="importoCompleto" ref="importoCompleto" />

                <input id="Verifica" @click="verifica" v-show="!verificaOK" :disabled="verificaOK || allvalidation.invalid" type="submit" value="Verifica" />
                <input id="Annulla" @click="annulla" :disabled="!verificaOK" type="submit" value="Modifica" />
                <input id="Offri" :class="{buttongreen:incorso,buttongrey:!incorso}" v-show="verificaOK && ! allvalidation.invalid" @click="offri" :disabled="!incorso" type="submit" value="Offri" />

                <br />
                <span style="font-size: 13px;">E' possibile inserire solo caratteri numerici</span>
                <br />
                <span style="margin-right:5px" class="red">{{ validation.errors[0] }}</span>
            </validation-provider>

            <span v-show="showBannerRialzoEccessivo" class='span-bold red'>
                <br /><b>Attenzione! Stai rilanciando oltre il 50% del prezzo corrente.</b>
            </span>

            <div v-if="showalertrilancio && (verificaOK && !allvalidation.invalid)">
                <span class='red'>Attenzione! al momento sei il migliore offerente. Sei sicuro di voler procedere con un nuovo rilancio?</span>
            </div>

        </validation-observer>
    </div>

</template>

<script>
    module.exports = {
        data: function () {
            return {
                importo: '',
                importoDecimale: '00',
                verificaOK: false,
                maxOfferta: 50,
                offertaCorrente: this.offerta, //importo dal componente padre il valore di offerta { min: , max:  };
                valoriRialzo: this.rialzo,
                minimoImpostato: false
            }
        },
        props: {
            pin: {
                type: String,
                required: true
            },
            incorso: {
                type: Boolean,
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
            progress: {
                type: Number,
                required: true
            },
            showalertrilancio: {
                type: Boolean,
                required: true
            }
        },
        mounted: function () {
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
            showBannerRialzoEccessivo: function () {
                //se il rialzo è diverso da 0 non devo mostrarlo mai
                if (this.rialzo.max) return false;

                try {
                    return parseFloat(this.importoCompleto) > (this.offertaCorrente.min * 1.5);
                } catch (ex) {
                    console.log(ex);
                    return false;
                }
            },
            importoCompleto: function () {

                if (!this.importo) return 0;

                this.$nextTick(function () {

                    //Se abbiamo impostato il minimo si imposta il verificaOK che cambia lo stato dei bottoni
                    if (this.minimoImpostato) {

                        this.$refs.importocompleto.validate().then(function (validSuccess) {
                            this.verificaOK = !!validSuccess;
                        }.bind(this));
                    }
                    else
                        //Altrimenti no
                        this.$refs.importocompleto.validate().then(function (validSuccess) {});

                    //In ogni caso imposta questo flag a false in modo che alla successiva computazione non abiliti i bottoni
                    this.minimoImpostato = false;
                });

                return Number(this.importo.replace(/\./g, '')) + Number(this.importoDecimale) / 100;
            }
        },
        methods: {
            ImpostaMinimo: function () {
                //PARTE INTERA
                this.importo = ((this.offertaCorrente.min * 100 - this.offertaCorrente.min * 100 % 100) / 100).toString();

                //PARTE DECIMALE
                this.importoDecimale = Math.ceil(this.offertaCorrente.min * 100 % 100);

                if (this.importoDecimale === 0) this.importoDecimale = '00';

                //VERIFICA
                this.verifica();

                //Imposta questo flag a true in modo che la computed faccia la verifica e modifichi eventualmente lo stato dei bottoni
                //(in ogno casi al primo ricalcolo della computed lo azzera)
                this.minimoImpostato = true;
            },
            verifica: function (e) {
                if (e) e.preventDefault();
                this.$refs.importocompleto.validate().then(function (validSuccess) {
                    this.verificaOK = !!validSuccess;
                }.bind(this));
                return false;
            },
            annulla: function (e) {
                if (e) e.preventDefault();
                this.$refs.all.reset();
                this.verificaOK = false;
                return false;
            },
            offri: function (e) {
                if (e) e.preventDefault();
                this.verificaOK = false;
                this.$emit('offerta', { importo: this.importoCompleto, pin: this.pin });
                return false;
            },
            onlyNumber: function (evt) {
                evt = evt || window.event;
                var charCode = evt.which || evt.keyCode;

                var imputNumber = (charCode > 47 && charCode < 58) || (charCode > 95 && charCode < 106) || charCode === 8 || charCode === 46 || charCode === 37 || charCode === 39;

                if (!imputNumber) {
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
</style>