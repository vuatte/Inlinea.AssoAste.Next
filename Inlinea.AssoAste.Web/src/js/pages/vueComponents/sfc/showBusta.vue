<template>
    <div>
        <div id="modal-showbusta" class="modal fade" tabindex="-1" role="dialog">
            <div class="modal-dialog" role="document">
                <div class="modal-content">
                    <div class="modal-header">
                        <button type='button' class='close' id='modal-showbusta-ok' aria-label='Close'><span aria-hidden='true'>&times;</span></button>
                        <h4 class="modal-title">{{titolo}}</h4>
                    </div>
                    <div class="modal-body">
                        <div v-if="show">
                            <p>
                                <span v-html="statoBusta"></span>
                                <span v-html="bolloVerificato"></span>
                            </p>

                            <div class="panel-group" id="accordionBusta" role="tablist" aria-multiselectable="true">

                                <div class="panel panel-primary">
                                    <div class="panel-heading" role="tab" id="h1">
                                        <h4 class="panel-title">
                                            <a role="button" class="trigger" data-toggle="collapse" data-parent="#accordion" href="#collapse1" aria-expanded="true" aria-controls="collapse1">
                                                Contenuto busta
                                            </a>
                                        </h4>
                                    </div>
                                    <div id="collapse1" class="panel-collapse collapse in" role="tabpanel" aria-labelledby="heading1">
                                        <div class="panel-body">
                                            <div v-if="allegatiBusta.length>0">
                                                <ol id="docList">
                                                    <li v-if="linkOffertaIntegralePDF!=null || linkOffertaIntegraleXML!=null || linkOffertaIntegraleP7M!=null">
                                                        Offerta integrale (<a v-if=" linkOffertaIntegraleXML!=null" :href='linkOffertaIntegraleXML' target='_blank'>XML</a><a v-if=" linkOffertaIntegralePDF!=null" :href='linkOffertaIntegralePDF' target='_blank'>,PDF</a><a v-if=" linkOffertaIntegraleP7M!=null" :href='linkOffertaIntegraleP7M' target='_blank'>,P7M</a>)
                                                    </li>
                                                    <li v-for="item in allegatiBusta">
                                                        <a v-show="item.url != null && item.url != ''" :href='item.url' target='_blank'>{{item.descrizione}}</a>
                                                        <span v-show="item.firmavalida==true && item.noteVerifica!=''" v-html="htmImgOk(item.noteVerifica)"></span>
                                                        <span v-show="item.firmavalida==false && item.noteVerifica!=''" v-html="htmImgNok(item.noteVerifica)"></span>                                                        
                                                    </li>
                                                </ol>
                                                <p class="piccolo" v-show="esisteDomandaFirmataNonValida && isrv && genereVendita==1">Si consiglia di verificare la regolarità della firma digitale anche tramite un proprio software</p>
                                            </div>                                           
                                            <div v-else>
                                                Nessun allegato
                                            </div>
                                        </div>
                                    </div>
                                </div>

                                <div class="panel panel-primary" v-if="contenutoPEC!=null">
                                    <div class="panel-heading" role="tab" id="h1">
                                        <h4 class="panel-title">
                                            <a class="collapsed trigger" role="button" data-toggle="collapse" data-parent="#accordion" href="#collapse4" aria-expanded="false" aria-controls="collapse3">
                                                PEC
                                            </a>
                                        </h4>
                                    </div>
                                    <div id="collapse4" class="panel-collapse collapse" role="tabpanel" aria-labelledby="heading4">
                                        <div class="panel-body">
                                            <div class="well" style="background-color: white; word-break: break-all;">
                                                <span><strong>Da: </strong>{{contenutoPEC.From}}</span>
                                                <br />
                                                <span><strong>A: </strong>{{contenutoPEC.To}}</span>
                                                <br />
                                                <span><strong>Oggetto: </strong>{{contenutoPEC.Subject}}</span>
                                                <br />
                                                <span><strong>Data: </strong>{{contenutoPEC.Date | date("DD/MM/YYYY HH:mm:ss")}}</span>
                                                <br />
                                                <div v-for="item in contenutoPEC.Allegati">
                                                    <div v-show="item.url != null && item.url != ''"><i class="fa fa-paperclip" aria-hidden="true"></i>&nbsp;<a :href='item.url' target='_blank'>{{item.descrizione}}</a></div>
                                                </div>
                                                <br />
                                                <span v-html="contenutoPEC.BodyHtmlText"></span>
                                            </div>
                                            <div style="text-align: right;"><i class="fa fa-envelope-o"></i>&nbsp;<a v-if="linkPEC!=null" :href='linkPEC' target='_blank'>PEC</a></div>
                                        </div>
                                    </div>
                                </div>


                                <div v-show="motivoEscl!=''" class="panel panel-primary">
                                    <div class="panel-heading" role="tab" id="h2">
                                        <h4 class="panel-title">
                                            <a class="collapsed trigger" role="button" data-toggle="collapse" data-parent="#accordion" href="#collapse2" aria-expanded="false" aria-controls="collapse2">
                                                Motivo esclusione
                                            </a>
                                        </h4>
                                    </div>
                                    <div id="collapse2" class="panel-collapse collapse" role="tabpanel" aria-labelledby="heading2">
                                        <div class="panel-body">
                                            <span class='span-bold'>{{motivoEscl}}</span><br />
                                        </div>
                                    </div>
                                </div>

                                <div v-if="tipoBusta!=1" class="panel panel-primary">
                                    <div class="panel-heading" role="tab" id="h3">
                                        <h4 class="panel-title">
                                            <a class="collapsed trigger" role="button" data-toggle="collapse" data-parent="#accordion" href="#collapse3" aria-expanded="false" aria-controls="collapse3">
                                                Codice partecipazione
                                            </a>
                                        </h4>
                                    </div>
                                    <div id="collapse3" class="panel-collapse collapse" role="tabpanel" aria-labelledby="heading3">
                                        <div class="panel-body">
                                            {{pin}}
                                        </div>
                                    </div>
                                </div>

                            </div>
                        </div>
                    </div>
                    <div v-if v-show="tipoBusta==1" class='modal-footer'>
                        <!--<button type='button' class='btn btn-primary' id='modal-showbusta-ok'>Ok</button>-->
                        <button v-show="tipoBusta==1" type='button' class='btn btn-primary' id='modal-showbusta-modifica'>Modifica</button>
                    </div>
                </div>
            </div>
        </div>
    </div>
</template>

<script>

    module.exports = {

        props: {
            isrv: {
                type: Boolean
            },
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
                statoBusta: '',
                bolloVerificato: '',
                allegatiBusta: [],
                motivoEscl: '',
                tipoBusta: null,
                genereVendita: null,   
                esisteDomandaFirmataNonValida: null,
                allegatiPEC: [],
                contenutoPEC: {},
                linkOffertaIntegraleXML: null,
                linkOffertaIntegralePDF: null,
                linkOffertaIntegraleP7M: null,
                linkPEC: null
            }
        },

        watch: {
            show: function (val) {
                if (val) {
                    var _vue = this;

                    at_wait_message('Lettura dati busta...');

                    ApiCaller.GetAsync({
                        api: '/busta/v1.0/allegati/' + _vue.pin,
                        done: function (response) {

                            resultData = JSON.parse(response.d);

                            _vue.tipoBusta = resultData.tipoBusta;
                            _vue.genereVendita = resultData.genereVendita;
                            _vue.esisteDomandaFirmataNonValida = resultData.esisteDomandaFirmataNonValida;

                            if (resultData.dataBusta !== null && resultData.dataBusta !== "") {
                                var _span_s = '';
                                var _span_e = '';
                                if (resultData.consNeiTermini !== null && resultData.consNeiTermini === false) {
                                    _span_s = '<span class="red"><strong>';
                                    _span_e = ' (oltre i termini di iscrizione)</strong></span>';
                                }
                                _vue.statoBusta = _span_s + "Busta " + (resultData.statoPIN === null || resultData.statoPIN === 0 ? "creata" : "consegnata") + " il " + resultData.dataBusta + _span_e;
                            }

                            if (resultData.bolloVerificato !== null && resultData.bolloVerificato !== "") {
                                _vue.bolloVerificato = '<br/>' + resultData.bolloVerificato;
                            }

                            _vue.allegatiBusta = resultData.documenti.filter(function (item) {
                                return item.isDoc;
                            });

                            _vue.linkOffertaIntegraleXML = resultData.linkOffertaIntegraleXML;
                            _vue.linkOffertaIntegralePDF = resultData.linkOffertaIntegralePDF;
                            _vue.linkOffertaIntegraleP7M = resultData.linkOffertaIntegraleP7M;
                            _vue.linkPEC = resultData.linkPEC;

                            var motivoEscl = resultData.documenti.filter(function (item) {
                                return !item.isDoc && !item.isMail && item.descrizione != null && item.descrizione != '';
                            });
                            if (motivoEscl.length > 0) {
                                _vue.motivoEscl = motivoEscl[0].descrizione;
                            } else _vue.motivoEscl = ''

                            _vue.contenutoPEC = resultData.contenutoPEC;
                           
                            $('#accordionBusta').collapse({
                                toggle: false
                            })

                            at_wait_message_stop();

                            $("#modal-showbusta").modal("show");
                        },
                        fail: function (error, guid) {
                            at_popup.error(error, guid);
                        }
                    });

                };
            }
        },

        mounted: function () {
            ;
            $("#modal-showbusta").modal({
                backdrop: 'static',
                keyboard: false,
                focus: true,
                show: false
            });

            setTimeout(function () {
                $("#modal-showbusta-ok").on("click", function () {
                    $("#modal-showbusta").modal("hide");
                    this.$emit('close');
                }.bind(this));

                $("#modal-showbusta-modifica").on("click", function () {
                    $("#modal-showbusta").modal("hide");
                    this.$emit('modifica', this.pin);
                }.bind(this));
            }.bind(this), 500);

        },

        methods: {
            htmImgOk: function (note) {
                return "<img  src='/images/firma-ok.png' : title='" + "" + note + "" + "' />";
            },
            htmImgNok: function (note) {
                return "<img  src='/images/firma-ko.png' : title='" + "" + note + "" + "' />";
            }
        }

    }
</script>
