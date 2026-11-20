
function CheckStatus(videoStatus) {
    if (VueLiveID) {
        VueLiveID.videoStatus.id = videoStatus.callID;
        VueLiveID.videoStatus.status = videoStatus.message.closeStatus;
        VueLiveID.videoStatus.jsonMessage = encodeURIComponent(JSON.stringify(videoStatus.message));
        VueLiveID.ChangeStatus();
    }
}

window.addEventListener("message", function (event) {
    switch (event.data.event) {
        case 'close':
            CheckStatus(event.data);
            break;
        case 'change':
            CheckStatus(event.data);
            break;
        case 'error':
            CheckStatus(event.data);
            break;
    }
});


$(document).ready(function () {

    window.VueLiveID = new Vue({
        el: '#vue-riconoscimento',

        data: {
            inizio: true,
            atterraggio: false,
            beforeVideo: true,
            liveIDLoader: false,
            liveIDLoaderSrc: '',
            datiRichiesta: {},
            showError: false,
            errorMessage: '',
            showSuccess: false,
            videoStatus: {
                id: null,
                status: null,
                jsonMessage: null
            }

        },


        mounted: function () {

            this.GetModel();

        },

        methods: {

            ChangeStatus: function () {
                this.liveIDLoader = false;
                if (this.videoStatus.status != null && this.videoStatus.status != '') {
                    this.atterraggio = true;
                    this.inizio = false;
                    if (this.videoStatus.status == "N") {
                        at_popup.success("<b>Video riconoscimento concluso con successo!</b><br/><br/><br/>Per <b>apporre la firma</b>, sarà necessario collegarsi alla pagina <a href='https://sws.firmacerta.it'>https://sws.firmacerta.it</a>  ed inserire il codice dispositivo assegnato e il pin ricevuti tramite mail. <br/><br/>Successivamente, cliccando sul pulsante 'Invia OTP tramite SMS' presente nella medesima pagina, verrà inviato, sul numero indicato in fase di attivazione, il <b>codice temporaneo (OTP)</b>, valido una sola volta, che permetterà di concludere il processo di firma.",
                            function () {
                                window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                            })
                    } else if (this.videoStatus.status == "S") {
                        at_popup.message("LiveID", "Video Riconoscimento sospeso dall'operatore Namirial. Per chiarimenti, contattare l’assistenza tecnica di Namirial S.p.A. al numero 071 63 494.",
                            function () {
                                window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                            });
                    } else if (this.videoStatus.status == "A") {
                        at_popup.message("LiveID", "Video Riconoscimento fallito. Per chiarimenti, contattare l’assistenza tecnica di Namirial S.p.A. al numero 071 63 494.",
                            function () {
                                window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                            });
                    } else if (this.videoStatus.status == "W") {
                        at_popup.message("LiveID", "Video Riconoscimento interrotto. Per chiarimenti, contattare l’assistenza tecnica di Namirial S.p.A. al numero 071 63 494",
                            function () {
                                window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                            });
                    } else {
                        at_popup.message("LiveID", "Video Riconoscimento interrotto. Per chiarimenti, contattare l’assistenza tecnica di Namirial S.p.A. al numero 071 63 494",
                            function () {
                                window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                            });
                    }
                }
            },

            GetModel: function () {
                var _vue = this;

                // Ottieni l'ID dal window.id_otp (impostato dalla view) o dai parametri URL come fallback
                let richiestaId = window.id_otp;
                console.log('window.id_otp value:', window.id_otp);

                if (!richiestaId || richiestaId === '') {
                    const urlParams = new URLSearchParams(window.location.search);
                    richiestaId = urlParams.get('id');
                    console.log('Fallback to URL param id:', richiestaId);
                }

                console.log('Final Richiesta ID used:', richiestaId);

                if (!richiestaId || richiestaId === '' || richiestaId === 'null') {
                    console.error('ID richiesta non trovato o vuoto');
                    alert('Errore: ID richiesta mancante');
                    return;
                }

                ApiCaller.GetAsync({
                    api: 'otp/datiliveid?id=' + richiestaId.toString(),
                    authentication: { apply: false },
                    done: function (data) {
                        console.log('API Response:', data);
                        console.log('data.d:', data.d);
                        console.log('Type of data:', typeof data);

                        var result;
                        if (data.d) {
                            result = JSON.parse(data.d);
                        } else {
                            result = data;
                        }

                        console.log('Parsed result:', result);

                        if (result && result.Ok) {
                            _vue.datiRichiesta = result.Dati;
                            _vue.atterraggio = false;
                            _vue.inizio = true;
                            _vue.beforeVideo = true;
                        } else {
                            console.log('API returned error or no result:', result);

                            // Se la richiesta non viene trovata, reindirizza alla pagina di inserimento
                            if (result && result.ErrorMessage && result.ErrorMessage.includes('non trovata')) {
                                window.location.href = '/ar/otp/nuovarichiesta';
                                return;
                            }

                            _vue.inizio = false;
                            _vue.atterraggio = true;
                            _vue.showSuccess = false;
                            _vue.errorMessage = result ? result.ErrorMessage : 'Errore nel caricamento dei dati 1';
                            _vue.showError = true;
                        }
                    }.bind(this),
                    fail: function (error, guid) {
                        console.error('Error fetching model:', error);
                        if (typeof at_popup !== 'undefined' && at_popup.error) {
                            at_popup.error('Errore nel caricamento dei dati 2', guid);
                        } else {
                            alert('Errore nel caricamento dei dati 3');
                        }
                    }
                });
            },

            ShowLiveID: function () {

                // Verifica che i dati siano stati caricati
                if (!this.datiRichiesta || Object.keys(this.datiRichiesta).length === 0) {
                    alert('Errore: dati non ancora caricati. Riprova tra qualche secondo.');
                    return;
                }

                let arrCertificati = new Array();
                arrCertificati.push("SOTTOSCRIZIONE");

                let tel = this.datiRichiesta.tel || '';
                var prefisso = "0039";
                var prefisso1 = tel.startsWith(prefisso);
                var prefisso2 = tel.startsWith("+39");
                if (!prefisso1 && !prefisso2) {
                    tel = prefisso.concat(tel);
                }

                var req_CF;
                var req_Pass;

                if (this.datiRichiesta.identificationType == 'PASSPORT') {
                    req_CF = false;
                    req_Pass = true;
                }
                else {
                    req_CF = true;
                    req_Pass = false;
                }

                var _readonlyCF = this.datiRichiesta.codiceFiscale == null ? 'false' : 'true';


                // PROP DA FIXARE
                console.log("YES");
                if (!this.datiRichiesta.codiceCatastaleNascita || this.datiRichiesta.codiceCatastaleNascita === null) {
                    if (this.datiRichiesta.comuneNascita && this.datiRichiesta.comuneNascita.toLowerCase().includes('pisa')) {
                        this.datiRichiesta.codiceCatastaleNascita = "G702";
                    }
                }
                if (!this.datiRichiesta.residenceCatastale || this.datiRichiesta.residenceCatastale === null) {
                    if (this.datiRichiesta.residenceLocality && this.datiRichiesta.residenceLocality.toLowerCase().includes('vecchiano')) {
                        this.datiRichiesta.residenceCatastale = "L702";
                    }
                }

                if (!this.datiRichiesta.dataNascita || this.datiRichiesta.dataNascita === null) {
                    console.log('Data nascita era null, impostando valore di default');
                    this.datiRichiesta.dataNascita = "1972-08-14";
                }
                //***************************************************************************************** */

                var varJson = {
                    "data": {
                        "name": { "label": "Nome", "datetype": "text", "required": true, "value": this.datiRichiesta.name, "order": 0 },
                        "surname": { "label": "Cognome", "datetype": "text", "required": true, "value": this.datiRichiesta.surname, "order": 1 },
                        "email": { "label": "Email", "datetype": "email", "required": true, "value": this.datiRichiesta.email, "order": 2 },
                        "tel": { "label": "Cellulare", "datetype": "tel", "required": true, "value": tel, "order": 3 },
                        "sesso": { "label": "Sesso", "datetype": "text", "required": true, "value": this.datiRichiesta.sesso, "order": 4 },
                        "residenceCountry": { "label": "Stato di Residenza", "datetype": "text", "required": true, "value": this.datiRichiesta.residenceCountry, "order": 5, "readonly": "true" },
                        "residenceState": { "label": "Provincia di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceState, "order": 6, "readonly": "true" },
                        "residenceLocality": { "label": "Comune di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceLocality, "order": 7, "readonly": "true" },
                        "residenceCatastale": { "label": "Codice Catastale di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceCatastale, "order": 8, "display": "none", "readonly": "true" },
                        "residenceIndirizzo": { "label": "Indirizzo di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceIndirizzo, "order": 9 },
                        "residenceCAP": { "label": "CAP di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceCAP, "order": 10 },
                        "codiceFiscale": { "label": "Codice Fiscale", "datetype": "text", "required": req_CF, "value": this.datiRichiesta.codiceFiscale, "order": 11, "readonly": _readonlyCF },
                        "passaporto": { "label": "Passaporto", "datetype": "text", "required": req_Pass, "value": this.datiRichiesta.passaporto, "order": 12 },
                        "document-type": { "label": "Tipo Documento", "datetype": "text", "required": true, "value": this.datiRichiesta.documenttype, "order": 13 },
                        "document-number": { "label": "Numero Documento", "datetype": "text", "required": true, "value": this.datiRichiesta.documentnumber, "order": 14 },
                        "document-issuing-authority": { "label": "Emesso Da", "datetype": "text", "required": true, "value": this.datiRichiesta.documentissuingauthority, "order": 15 },
                        "document-date-of-issue": { "label": "Data Emissione", "datetype": "date", "required": true, "value": this.datiRichiesta.documentdateofissue, "order": 16 },
                        "document-date-of-expiry": { "label": "Data Scadenza", "datetype": "date", "required": true, "value": this.datiRichiesta.documentdateofexpiry, "order": 17 },
                        "prodotto": { "label": "Prodotto", "datetype": "text", "required": true, "value": "Firma Remota", "order": 18, "readonly": "true" },
                        "statoNascita": { "label": "Stato di Nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.statoNascita, "order": 19 },
                        "comuneNascita": { "label": "Comune di Nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.comuneNascita, "order": 20 },
                        "dataNascita": { "label": "Data di Nascita", "datetype": "date", "required": true, "value": this.datiRichiesta.dataNascita, "order": 21 },
                        "codiceCatastaleNascita": { "label": "Codice catastale nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.codiceCatastaleNascita, "order": 22, "display": "none", "readonly": "true" },
                        "provinciaNascita": { "label": "Provincia di Nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.provinciaNascita, "order": 23 },
                        "consensoPrivacy": { "label": "Condizioni Generali", "datetype": "checkbox", "required": true, "value": true, "order": 24, "display": "none" },
                        "dispFirma": { "label": "Tipo Dispositivo", "datetype": "number", "required": true, "value": "7", "order": 25, "display": "none" },
                        "tipoBusta": { "label": "Tipo Busta Cieca", "datetype": "number", "required": true, "value": "5", "order": 26, "display": "none" },
                        "tipoOtp": { "label": "Tipo OTP", "datetype": "number", "required": true, "value": "3", "order": 27, "display": "none" },
                        "idUsageLimit": { "label": "Limiti d'uso", "datetype": "number", "required": true, "value": "", "order": 28, "display": "none" },
                        "emailDisabledHsmExt": { "label": "Disabilita mail", "datetype": "checkbox", "required": true, "value": true, "order": 29, "display": "none" },
                        "onlyCheck": { "label": "Solo Check", "datetype": "checkbox", "required": true, "value": false, "order": 30, "display": "none" },
                        "identificationType": { "label": "Tipo identificazione", "datetype": "text", "required": true, "value": this.datiRichiesta.identificationType, "order": 31, "display": "none" },
                        "certificati": { "label": "Tipo Certificati", "datetype": "array", "required": true, "value": arrCertificati, "order": 32, "readonly": "true", "display": "none" },
                        "cityzen": { "label": "Cittadinanza", "datetype": "text", "required": true, "value": this.datiRichiesta.cityzen, "order": 33, "readonly": "true" }
                    },
                    "lang": this.datiRichiesta.lang,
                    "restore_email": this.datiRichiesta.restore_email,
                    "liveid_name": this.datiRichiesta.liveid_name,
                    "liveid_surname": this.datiRichiesta.liveid_surname,
                    "liveid_email": this.datiRichiesta.liveid_email,
                    "liveid_servercallback": { "url": window.NamirialLiveID.ServerCallBack, "otherParams": { "id_interno": this.datiRichiesta.idRichiesta, "CF": this.datiRichiesta.codiceFiscale, "Cognome": this.datiRichiesta.surname } }
                };

                console.log(JSON.stringify(varJson));

                var varJson_ify = encodeURIComponent(JSON.stringify(varJson));

                // Usa il path fisso per l'ambiente di test come nel progetto funzionante
                this.liveIDLoaderSrc = 'https://' + window.NamirialLiveID.Url + '/app/service-webrtc_test/?lang=' + window.NamirialLiveID.Lingua + '&id_organization=' + window.NamirialLiveID.LRA + '&direct=' + NamirialLiveID.DirectValue + '&id_process=' + window.NamirialLiveID.ProcessLRA + '&json=' + varJson_ify;

                // Nasconde tutte le istruzioni e mostra l'iframe a schermo pieno
                this.beforeVideo = false;
                this.inizio = false;
                this.liveIDLoader = true;
            },

            ShowNamirialV2: function () {


                if (!this.datiRichiesta || Object.keys(this.datiRichiesta).length === 0) {
                    alert('Errore: dati non ancora caricati. Riprova tra qualche secondo.');
                    return;
                }

                let arrCertificati = new Array();
                arrCertificati.push("SOTTOSCRIZIONE");

                let tel = this.datiRichiesta.tel || '';
                var prefisso = "0039";
                var prefisso1 = tel.startsWith(prefisso);
                var prefisso2 = tel.startsWith("+39");
                if (!prefisso1 && !prefisso2) {
                    tel = prefisso.concat(tel);
                }

                var req_CF;
                var req_Pass;
                var CF = this.datiRichiesta.codiceFiscale;
                var passPort = "";

                if (this.datiRichiesta.identificationType == 'PASSPORT') {
                    req_CF = false;
                    req_Pass = true;
                    CF = "";
                    passPort = this.datiRichiesta.documentnumber;
                }
                else {
                    req_CF = true;
                    req_Pass = false;
                }

                var _readonlyCF = this.datiRichiesta.codiceFiscale == null ? 'false' : 'true';



                //***************************************************************************************** */

                var varJson = {
                    "data": {
                        "name": { "label": "Nome", "datetype": "text", "required": true, "value": this.datiRichiesta.name, "order": 0 },
                        "surname": { "label": "Cognome", "datetype": "text", "required": true, "value": this.datiRichiesta.surname, "order": 1 },
                        "email": { "label": "Email", "datetype": "email", "required": true, "value": this.datiRichiesta.email, "order": 2 },
                        "tel": { "label": "Cellulare", "datetype": "tel", "required": true, "value": tel, "order": 3 },
                        "sesso": { "label": "Sesso", "datetype": "text", "required": true, "value": this.datiRichiesta.sesso, "order": 4 },
                        "residenceCountry": { "label": "Stato di Residenza", "datetype": "text", "required": true, "value": this.datiRichiesta.residenceCountry, "order": 5, "readonly": "true" },
                        "residenceState": { "label": "Provincia di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceState.toUpperCase(), "order": 6, "readonly": "true" },
                        "residenceLocality": { "label": "Comune di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceLocality.toUpperCase(), "order": 7, "readonly": "true" },
                        "residenceCatastale": { "label": "Codice Catastale di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceCatastale, "order": 8, "display": "none", "readonly": "true" },
                        "residenceIndirizzo": { "label": "Indirizzo di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceIndirizzo, "order": 9 },
                        "residenceCAP": { "label": "CAP di Residenza", "datetype": "text", "required": false, "value": this.datiRichiesta.residenceCAP, "order": 10 },
                        "codiceFiscale": { "label": "Codice Fiscale", "datetype": "text", "required": req_CF, "value": CF, "order": 11, "readonly": _readonlyCF },
                        "passaporto": { "label": "Passaporto", "datetype": "text", "required": req_Pass, "value": passPort, "order": 12 },
                        "document-type": { "label": "Tipo Documento", "datetype": "text", "required": true, "value": this.datiRichiesta.documenttype, "order": 13 },
                        "document-number": { "label": "Numero Documento", "datetype": "text", "required": true, "value": this.datiRichiesta.documentnumber, "order": 14 },
                        "document-issuing-authority": { "label": "Emesso Da", "datetype": "text", "required": true, "value": this.datiRichiesta.documentissuingauthority, "order": 15 },
                        "document-date-of-issue": { "label": "Data Emissione", "datetype": "date", "required": true, "value": this.datiRichiesta.documentdateofissue, "order": 16 },
                        "document-date-of-expiry": { "label": "Data Scadenza", "datetype": "date", "required": true, "value": this.datiRichiesta.documentdateofexpiry, "order": 17 },
                        "prodotto": { "label": "Prodotto", "datetype": "text", "required": true, "value": "Firma Remota", "order": 18, "readonly": "true" },
                        "statoNascita": { "label": "Stato di Nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.statoNascita, "order": 19 },
                        "comuneNascita": { "label": "Comune di Nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.comuneNascita.toUpperCase(), "order": 20 },
                        "dataNascita": { "label": "Data di Nascita", "datetype": "date", "required": true, "value": this.datiRichiesta.dataNascita, "order": 21 },
                        "codiceCatastaleNascita": { "label": "Codice catastale nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.codiceCatastaleNascita, "order": 22, "display": "none", "readonly": "true" },
                        "provinciaNascita": { "label": "Provincia di Nascita", "datetype": "text", "required": true, "value": this.datiRichiesta.provinciaNascita.toUpperCase(), "order": 23 },
                        "consensoPrivacy": { "label": "Condizioni Generali", "datetype": "checkbox", "required": true, "value": true, "order": 24, "display": "none" },
                        "dispFirma": { "label": "Tipo Dispositivo", "datetype": "number", "required": true, "value": this.datiRichiesta.dispFirma, "order": 25, "display": "none" },
                        "tipoBusta": { "label": "Tipo Busta Cieca", "datetype": "number", "required": true, "value": "5", "order": 26, "display": "none" },
                        "tipoOtp": { "label": "Tipo OTP", "datetype": "number", "required": true, "value": "3", "order": 27, "display": "none" },
                        "idUsageLimit": { "label": "Limiti d'uso", "datetype": "number", "required": true, "value": "", "order": 28, "display": "none" },
                        "emailDisabledHsmExt": { "label": "Disabilita mail", "datetype": "checkbox", "required": true, "value": true, "order": 29, "display": "none" },
                        "onlyCheck": { "label": "Solo Check", "datetype": "checkbox", "required": true, "value": false, "order": 30, "display": "none" },
                        "identificationType": { "label": "Tipo identificazione", "datetype": "text", "required": true, "value": this.datiRichiesta.identificationType, "order": 31, "display": "none" },
                        "certificati": { "label": "Tipo Certificati", "datetype": "array", "required": true, "value": arrCertificati, "order": 32, "readonly": "true", "display": "none" },
                        "cityzen": { "label": "Cittadinanza", "datetype": "text", "required": true, "value": this.datiRichiesta.cityzen, "order": 33, "readonly": "true" }
                    },
                    "lang": this.datiRichiesta.lang,
                    "restore_email": this.datiRichiesta.restore_email,
                    "liveid_name": this.datiRichiesta.liveid_name,
                    "liveid_surname": this.datiRichiesta.liveid_surname,
                    "liveid_email": this.datiRichiesta.liveid_email,
                    "liveid_servercallback": { "url": window.NamirialLiveID.ServerCallBack, "otherParams": { "id_interno": this.datiRichiesta.idRichiesta } }
                };


                console.log(JSON.stringify(varJson));
                //return;

                // Codifica varJson in base64
                var varJsonString = JSON.stringify(varJson);
                var varJsonBase64 = btoa(unescape(encodeURIComponent(varJsonString)));

                console.log('Chiamata NamirialV2 con parametro base64 (lunghezza: ' + varJsonBase64.length + ')');

                var form = document.createElement('form');
                form.method = 'POST';
                form.action = window.location.origin + '/FirmaDigitale/NamirialV2?idOperatore=' + this.datiRichiesta.ID_Operatore;
                form.target = 'namirial-iframe'; 
                form.style.display = 'none';

                var input = document.createElement('input');
                input.type = 'hidden';
                input.name = 'jsonData';
                input.value = varJsonBase64;
                form.appendChild(input);

                document.body.appendChild(form);

                this.liveIDLoaderSrc = 'about:blank'; 

                this.beforeVideo = false;
                this.inizio = false;
                this.liveIDLoader = true;

                // Aspetta che Vue aggiorni il DOM e l'iframe sia visibile, poi invia il form
                this.$nextTick(function() {
                    var iframe = document.querySelector('.fullscreen-iframe');
                    if (iframe) {
                        iframe.name = 'namirial-iframe';
                        form.submit();
                        setTimeout(function() {
                            document.body.removeChild(form);
                        }, 100);
                    }
                });
            }
        }

    });


});
