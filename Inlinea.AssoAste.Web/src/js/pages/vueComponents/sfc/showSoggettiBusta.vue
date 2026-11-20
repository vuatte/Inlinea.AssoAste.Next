<template>
    <div>
        <div class="modal fade" id="modal-soggettibusta" tabindex="-1" role="dialog" aria-labelledby="myModalLabel2">
            <div class="modal-dialog modal-lg" role="document">
                <div class="modal-content">
                    <div class='modal-header'>
                        <button type='button' class='close' id='modal-soggettibusta-ok' aria-label='Close'><span aria-hidden='true'>&times;</span></button>
                        <h5 class='modal-title'>
                            Soggetti busta
                        </h5>
                    </div>
                    <div class="modal-body">
                        <div v-if="show">
                            <div v-for="(item,index) in soggettiBusta">
                                <a :class="item.InEvidenza ? 'btn btn-grey btn-block btn-collapse margin-top-10' : 'btn btn-grey btn-block btn-collapse margin-top-10 collapsed'" data-toggle="collapse" :data-target="'#collapse-sb-' + item.Id" :aria-expanded="item.InEvidenza ? 'true' : 'false'" aria-controls="collapseExample2">
                                    <i class="fa fa-chevron-right"></i>{{item.TipoSoggettoStr}}
                                </a>
                                <div :class="item.InEvidenza ? 'in-evidenzaBianco collapse in' : 'in-evidenzaBianco collapse'" :id="'collapse-sb-' + item.Id" :aria-expanded="item.InEvidenza ? 'true' : 'false'">
                                    <p class="mb-1">
                                        Cognome: <strong> {{item.Cognome}}</strong>
                                    </p>
                                    <p class="mb-1">
                                        Nome: <strong> {{item.Nome}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.ComuneNascita">
                                        Comune nascita: <strong> {{item.ComuneNascita}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.DataNascita">
                                        Data nascita: <strong> {{item.DataNascita | date("DD/MM/YYYY")}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.CodiceFiscale">
                                        Codice fiscale: <strong> {{item.CodiceFiscale}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.Email">
                                        Email: <strong> {{item.Email}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.Pec">
                                        PEC: <strong> {{item.Pec}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.Telefono">
                                        Telefono: <strong> {{item.Telefono}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.IndirizzoResidenza">
                                        Indirizzo residenza: <strong> {{item.IndirizzoResidenza}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.ComuneResidenza">
                                        Comune residenza: <strong> {{item.ComuneResidenza}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.CapResidenza">
                                        CAP residenza: <strong> {{item.CapResidenza}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.ProvinciaResidenza">
                                        Provincia residenza: <strong> {{item.ProvinciaResidenza}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.IndirizzoDomicilio">
                                        Indirizzo domicilio: <strong> {{item.IndirizzoDomicilio}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.ComuneDomicilio">
                                        Comune domicilio: <strong> {{item.ComuneDomicilio}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.CapDomicilio">
                                        CAP domicilio: <strong> {{item.CapDomicilio}}</strong>
                                    </p>
                                    <p class="mb-1"v-if="item.ProvinciaDomicilio">
                                        Provincia domicilio: <strong> {{item.ProvinciaDomicilio}}</strong>
                                    </p>

                                    <p class="mb-1"v-show="item.ModalitaPartecipazione!=''">
                                        Modalità partecipazione: <strong> <span v-html="item.ModalitaPartecipazione"></span></strong>
                                    </p>

                                    <p class="mb-1"v-show="item.titoloPartecipazione!=''">
                                        Titolo partecipazione: <strong> {{item.titoloPartecipazione}}</strong>
                                    </p>

                                    <p class="mb-1"v-show="item.tipoOfferente!=''">
                                        Tipo offerente: <strong> {{item.tipoOfferente}}</strong>
                                    </p>

                                    <p class="mb-1"v-show="item.dirittoProprietà!=''">
                                        Diritto proprietà: <strong> {{item.dirittoProprietà}}</strong>
                                    </p>

                                    <p class="mb-1"v-show="item.quotaPartecipazione!=''">
                                        Quota partecipazione: <strong> {{item.quotaPartecipazione}}</strong>
                                    </p>
                                </div>
                            </div>
                        </div>
                    </div>
                    <!--<div class='modal-footer'>
                        <button type='button' class='btn btn-primary' id='modal-soggettibusta-ok'>Ok</button>
                    </div>-->
                </div>
            </div>
        </div>
    </div>
</template>

<script>

    module.exports = {

        props: {
            pin: {
                type: String
            },
            show: {
                type: Boolean
            },
            titolo: {
                type: String
            }
        },

        data: function () {
            return {
                soggettiBusta: {}
            }
        },

        watch: {
            show: function (val) {
                if (val) {
                    var _vue = this;
                    ApiCaller.GetAsync({
                        api: '/busta/v1.0/soggetti/' + _vue.pin,
                        done: function (response) {
                            _vue.soggettiBusta = JSON.parse(response.d);
                            $("#modal-soggettibusta").modal("show");
                        },
                        fail: function (error, guid) {
                            at_popup.error(error, guid);
                        }
                    });
                };
            }
        },

        mounted: function () {
            $("#modal-soggettibusta").modal({
                backdrop: 'static',
                keyboard: false,
                focus: true,
                show: false
            });

            setTimeout(function () {
                $("#modal-soggettibusta-ok").on("click", function () {
                    $("#modal-soggettibusta").modal("hide");
                    this.$emit('close');
                }.bind(this));

            }.bind(this), 500);
        },

        methods: {

        }

    }
</script>
