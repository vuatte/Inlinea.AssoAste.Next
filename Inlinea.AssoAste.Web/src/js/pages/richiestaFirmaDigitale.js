/*
  Richiesta OTP
 */


Vue.component('datepicker', vuejsDatepicker)

function apiCall(endpoint, options = {}) {
    // Get base URL from server-side configuration or fallback to API port
    let baseUrl = window.AT_Urls?.BaseApiUrl || 'https://localhost:44301/api/';

    if (!baseUrl || baseUrl.trim() === '') {
        baseUrl = 'https://localhost:44301/api/';
    }

    // Ensure baseUrl ends with slash for proper concatenation
    if (!baseUrl.endsWith('/')) {
        baseUrl += '/';
    }

    let finalUrl;
    if (endpoint.startsWith('http')) {
        finalUrl = endpoint;
    } else {
        // Remove leading slash from endpoint if baseUrl already ends with slash
        if (endpoint.startsWith('/')) {
            endpoint = endpoint.substring(1);
        }
        finalUrl = baseUrl + endpoint;
    }

    console.log('API Call URL:', finalUrl);

    const defaultOptions = {
        headers: {
            'Content-Type': 'application/json'
        }
    };

    return fetch(finalUrl, { ...defaultOptions, ...options });
}

$(document).ready(function () {

    // VeeValidate rimosso - usiamo validazione HTML5 nativa


    var vm = {};

    vm = new Vue({
        el: '#vue-richiesta',

        data: {
            isMounted: false,
            showFormRichiesta: true,
            showSuccess: false,
            showError: false,
            errorMessage: '',

            modelRichiesta: {},
            province: [],
            comuni: [],
            stati: [],
            statiResidenza: [],
            comuniNascita: [],
            sedi: [],
            descrizioneUfficio: '',
            descrizioneCosto: '',
            metodoPagamentoVisible: false,
            descrContanti: '',
            metodoCCVisible: false,
            metodoBonificoVisible: false,
            metodoContantiVisible: false,
            datisede: {
                Orari: '',
                Telefono: '',
                Email: '',
                Note: ''
            },

        },

        computed: {
            rulesCodiceFiscale: function () {
                if (this.CFNonObbligatorio) return '';
                return 'required|regex:^[A-Za-z]{6}[0-9]{2}[abcdehlmprstABCDEHLMPRST]{1}[0-9]{2}[A-Za-z]{1}[0-9A-Za-z]{3}[A-Za-z]{1}$';
            },
            CFNonObbligatorio: function () {
                return (this.modelRichiesta.Cittadinanza !== 'italiana' && this.modelRichiesta.IdNazioneResidenza !== 100);
            },

            DocumentiPersonaliCount: function () {
                if (this.modelRichiesta.DocumentiPersonmali) {
                    return this.modelRichiesta.DocumentiPersonmali.length;
                }
                return 0;
            }

        },

        watch: {

        },

        mounted: function () {
            this.initializeModel();
            // this.GetSedi();
            this.GetProvince();
            this.GetStati();
            this.initializeComuniNascita();
        },

        methods: {
            getMaxBirthDate: function() {
                // Data massima per nascita: 18 anni fa dalla data odierna
                var today = new Date();
                var maxDate = new Date(today.getFullYear() - 18, today.getMonth(), today.getDate());
                return maxDate.toISOString().split('T')[0];
            },
            changeUfficio: function () {
                let val = this.modelRichiesta.IdSede;
                if (val != null) {
                    var sedeSel = this.sedi.filter(function (s) {
                        return s.idSede == val;
                    });
                    if (sedeSel.length > 0) {
                        let sede = sedeSel[0];
                        this.modelRichiesta.CostoFisico = sede.costoOTP;

                        this.datisede.Orari = sede.orari ?? '';
                        this.datisede.Telefono = sede.telefono ?? '';
                        this.datisede.Email = sede.email ?? '';
                        this.datisede.Note = sede.noteAT ?? '';

                        if (sede.costoOTP == 0) {
                            this.descrizioneCosto = 'GRATIS';
                            this.metodoPagamentoVisible = false;
                            this.modelRichiesta.MetodoPagamento = 'gratis';
                        } else {
                            this.metodoPagamentoVisible = true;
                            var costoIvato = (sede.costoOTP * this.modelRichiesta.Iva) / 100 + sede.costoOTP;
                            this.descrizioneCosto = '€ ' + formatDecimal(sede.costoOTP, 2) + ' + IVA (TOT = <b>€ ' + formatDecimal(costoIvato, 2) + '</b>)';
                        }

                        if (this.metodoPagamentoVisible) {                            
                            this.metodoBonificoVisible = true;                            
                            this.metodoCCVisible = true;
                            if (sede) {
                                if (sede.pagamentiAccettati == TipoPagamentoAccettatoSedi.contanti) {
                                    this.descrContanti = 'Contanti presso Ufficio';
                                    this.metodoContantiVisible = true;
                                } else if (sede.pagamentiAccettati == TipoPagamentoAccettatoSedi.pos) {
                                    this.descrContanti = 'Pos presso Ufficio';
                                    this.metodoContantiVisible = true;
                                } else if (sede.pagamentiAccettati == TipoPagamentoAccettatoSedi.pos + TipoPagamentoAccettatoSedi.contanti) {
                                    this.descrContanti = 'Contanti/Pos presso Ufficio';
                                    this.metodoContantiVisible = true;
                                } else {
                                    this.metodoContantiVisible = false;
                                }
                            }
                        }
                    }
                }
            },
            changeRiconoscimento_old: function () {
                alert(this.modelRichiesta.Riconoscimento);
                if (this.modelRichiesta.Riconoscimento == 'WEBCAM') {
                    this.descrizioneUfficio = '';
                    var costoIvato = (this.modelRichiesta.CostoWebCam * this.modelRichiesta.Iva) / 100 + this.modelRichiesta.CostoWebCam;
                    this.descrizioneCosto = '€ ' + formatDecimal(this.modelRichiesta.CostoWebCam, 2) + ' + IVA (TOT = <b>€ ' + formatDecimal(costoIvato, 2) + '</b>)';
                    this.metodoPagamentoVisible = true;
                    this.metodoBonificoVisible = true;
                    this.metodoCCVisible = true;
                    this.metodoContantiVisible = false;
                    this.modelRichiesta.IdSede = null;
                } else if (this.modelRichiesta.Riconoscimento == 'FISICO') {
                    this.metodoBonificoVisible = false;
                    this.metodoBonificoVisible = false;
                    this.metodoCCVisible = false;
                    this.metodoContantiVisible = false;
                } else if (this.modelRichiesta.Riconoscimento == null) {
                    this.metodoPagamentoVisible = false;
                    this.metodoBonificoVisible = false;
                    this.metodoCCVisible = false;
                    this.metodoContantiVisible = false;
                }
            },
            changeRiconoscimento: function() {
                if (this.modelRichiesta.TipoDocumento == 'PASS') {
                    this.modelRichiesta.IdProvinciaNascita = '0';
                    this.modelRichiesta.IdProvinciaNascita.disable = true;
                    this.modelRichiesta.StatoNascita =  null;

                } else {
                    this.modelRichiesta.IdProvinciaNascita.disable = false;
                }
            },
            ChangeProvincia: function (event) {
                this.GetComuni(this.modelRichiesta.IdProvincia);
                this.modelRichiesta.IdComune = null;
                this.modelRichiesta.StatoResidenza = null;

                if (this.modelRichiesta.IdProvincia != '0') {
                    this.modelRichiesta.StatoResidenza = 'IT';
                }
            },
            ChangeProvinciaNascita: function (event) {
                this.GetComuniNascita(this.modelRichiesta.IdProvinciaNascita);
                this.modelRichiesta.IdComuneNascita = null;
                this.modelRichiesta.StatoNascita = null;

                if (this.modelRichiesta.IdProvinciaNascita != '0') {
                    this.modelRichiesta.StatoNascita = 'IT';
                    this.modelRichiesta.TipoDocumento = '';
                } else
                {
                    this.modelRichiesta.TipoDocumento = 'PASS';
                }
            },
            ChangeStatoNascita: function (event) {
                if (this.modelRichiesta.StatoNascita !== 'IT') {
                    this.modelRichiesta.IdProvinciaNascita = '0';
                    this.modelRichiesta.TipoDocumento = 'PASS';
                } else {
                    this.modelRichiesta.TipoDocumento = '';
                    this.modelRichiesta.IdProvinciaNascita = null;
                }
            },
            ChangeStatoResidenza: function (event) {
                if (this.modelRichiesta.StatoResidenza !== 'IT') {
                    this.modelRichiesta.IdProvincia = '0';
                } else
                {
                    this.modelRichiesta.IdProvincia = '';
                }
            },
            initializeComuniNascita: function () {
                this.comuniNascita = [{
                    Id: null,
                    Comune: 'Seleziona prima la Provincia di Nascita'
                }];
            },
            initializeModel: function () {
                // Preleva i dati dal server se disponibili
                var serverData = window.ServerModel || {};

                // Debug: verifica se i dati del server sono disponibili
                console.log('Initializing model with server data:', serverData);

                this.modelRichiesta = {
                    TipoDocumento: null,
                    NumeroDocumento: '',
                    EmessoIl: '',
                    EmessoDa: '',
                    ScadeIl: '',
                    Cellulare: serverData.Cellulare || '',
                    Email: serverData.Email || '',
                    Riconoscimento: null,
                    Lingua: null,
                    IdSede: null,
                    Cognome: serverData.Cognome || '',
                    Nome: serverData.Nome || '',
                    Sesso: '',
                    DataNascita: '',
                    StatoNascita: 'IT',
                    StatoResidenza: 'IT',
                    IdProvinciaNascita: null,
                    IdComuneNascita: null,
                    Cittadinanza: 'italiana',
                    Indirizzo: serverData.Indirizzo || '',
                    IdProvincia: null,
                    IdComune: null,
                    CAP: serverData.Cap || '',
                    CF: serverData.CF || '',
                    PartitaIva: serverData.PartitaIva || '',
                    NeedComune: true,
                    CFUtenteRegolare: false,
                    incidentId: serverData.incidentId || null,
                    dispFirma: serverData.dispFirma || 7,
                    IDANA: serverData.IDANA || null,
                    CCNascita: null,
                    CCResidenza: null,
                    Id_Operatore: serverData.Id_Operatore || null,
                };
                this.showFormRichiesta = true;
                this.showError = false;
                this.isMounted = true;
            },
            GetSedi: function () {
                apiCall('/otp/v1.0/sedi')
                .then(response => {
                    if (!response.ok) {
                        throw new Error('Network response was not ok');
                    }
                    return response.json();
                })
                .then(data => {
                    var elenco = data.d ? JSON.parse(data.d) : data || [];
                    this.sedi = [{
                        sede: 'Seleziona un ufficio',
                        orari: '',
                        noteAT: '',
                        idSede: null,
                        telefono: '',
                        email: '',
                        costoOTP: 0,
                        pagamentiAccettati: 0
                    }].concat(elenco.map(function (s) {
                        return {
                            sede: s.sede + ' - ' + s.indirizzo,
                            orari: s.orari,
                            noteAT: s.noteAT,
                            idSede: s.idSede,
                            telefono: s.telefono,
                            email: s.email,
                            costoOTP: s.costoOTP,
                            pagamentiAccettati: s.pagamentiAccettati
                        };
                    }));
                })
                .catch(error => {
                    console.error('Error fetching sedi:', error);
                    if (typeof at_popup !== 'undefined' && at_popup.error) {
                        at_popup.error('Errore nel caricamento delle sedi', '');
                    }
                });
            },
            GetProvince: function () {
                apiCall('otp/province/lista')
                .then(response => {
                    if (!response.ok) {
                        throw new Error('Network response was not ok');
                    }
                    return response.json();
                })
                .then(data => {
                    this.province = [{
                        ID: null,
                        Provincia: 'Seleziona la Provincia'
                    }];

                    if (data && Array.isArray(data)) {
                        const mappedProvinces = data.map(p => ({
                            ID: p.value,
                            Provincia: p.label
                        }));
                        this.province = this.province.concat(mappedProvinces);
                    }
                })
                .catch(error => {
                    console.error('Error fetching province:', error);
                    console.error('Error details:', {
                        message: error.message,
                        stack: error.stack,
                        name: error.name
                    });
                    if (typeof at_popup !== 'undefined' && at_popup.error) {
                        at_popup.error('Errore nel caricamento delle province: ' + error.message, '');
                    } else {
                        alert('Errore nel caricamento delle province: ' + error.message);
                    }
                });
            },
            GetStati: function () {
                apiCall('otp/stati/lista')
                    .then(response => {
                        if (!response.ok) {
                            throw new Error('Network response was not ok');
                        }
                        return response.json();
                    })
                    .then(data => {
                        this.stati = [{
                            Nazione: 'Seleziona lo stato',
                            Sigla: null,
                            CodiceAT: null
                        }];

                        if (data && Array.isArray(data)) {
                            const mappedStati = data.map(p => ({
                                Nazione: p.Nazione,
                                Sigla: p.Sigla,
                                CodiceAT: p.codiceAT
                            }));
                            this.stati = this.stati.concat(mappedStati);
                        }
                    })
                    .catch(error => {
                        console.error('Error fetching stati:', error);
                        console.error('Error details:', {
                            message: error.message,
                            stack: error.stack,
                            name: error.name
                        });
                        if (typeof at_popup !== 'undefined' && at_popup.error) {
                            at_popup.error('Errore nel caricamento degli stati: ' + error.message, '');
                        } else {
                            alert('Errore nel caricamento degli stati: ' + error.message);
                        }
                    });
            },
            GetComuni: function (idprov) {
                apiCall('otp/comuni/lista?Idprovincia=' + idprov + '&ExcludeZero=false')
                .then(response => {
                    if (!response.ok) {
                        throw new Error('Network response was not ok');
                    }
                    return response.json();
                })
                .then(data => {
                    // Il controller restituisce direttamente l'array di comuni
                    this.comuni = [{
                        Id: null,
                        Comune: 'Seleziona il Comune'
                    }];

                    if (data && Array.isArray(data)) {
                        this.comuni = this.comuni.concat(data);
                    }
                })
                .catch(error => {
                    console.error('Error fetching comuni:', error);
                    if (typeof at_popup !== 'undefined' && at_popup.error) {
                        at_popup.error('Errore nel caricamento dei comuni', '');
                    }
                });
            },
            GetComuniNascita: function (idprov) {
                apiCall('otp/comuni/lista?Idprovincia=' + idprov + '&ExcludeZero=false')
                .then(response => {
                    if (!response.ok) {
                        throw new Error('Network response was not ok');
                    }
                    return response.json();
                })
                .then(data => {
                    // Il controller restituisce direttamente l'array di comuni
                    this.comuniNascita = [{
                        Id: null,
                        Comune: 'Seleziona il Comune di Nascita'
                    }];

                    if (data && Array.isArray(data)) {
                        this.comuniNascita = this.comuniNascita.concat(data);
                    }
                })
                .catch(error => {
                    console.error('Error fetching comuni nascita:', error);
                    if (typeof at_popup !== 'undefined' && at_popup.error) {
                        at_popup.error('Errore nel caricamento dei comuni di nascita', '');
                    }
                });
            },
            abort: function () {
                if (typeof at_popup !== 'undefined' && at_popup.confirm) {
                    at_popup.confirm('Conferma', 'Confermi di annullare la richiesta?', function () {
                        window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                    });
                } else {
                    if (confirm('Confermi di annullare la richiesta?')) {
                        window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                    }
                }
            },
            confirm: function () {
                var _vue = this;

                document.getElementById("loading").classList.remove("d-none");

                // Validazione usando HTML5 form validation
                var form = document.querySelector('.needs-validation');
                if (!form.checkValidity()) {
                    form.classList.add('was-validated');
                    document.getElementById("loading").classList.add("d-none");
                    alert('Per favore compila tutti i campi obbligatori');
                    return;
                }

                // Validazione aggiuntiva dei campi base
                if (!this.modelRichiesta.TipoDocumento ||
                    !this.modelRichiesta.NumeroDocumento ||
                    !this.modelRichiesta.Nome ||
                    !this.modelRichiesta.Cognome ||
                    !this.modelRichiesta.Email ||
                    !this.modelRichiesta.Cellulare) {

                    document.getElementById("loading").classList.add("d-none");
                    alert('Compilare almeno i campi base obbligatori');
                    return;
                }

                // Debug: Log what we're about to send
                console.log('=== SENDING REQUEST ===');
                console.log('IdProvincia:', _vue.modelRichiesta.IdProvincia, 'Type:', typeof _vue.modelRichiesta.IdProvincia);
                console.log('IdComune:', _vue.modelRichiesta.IdComune, 'Type:', typeof _vue.modelRichiesta.IdComune);
                console.log('IdProvinciaNascita:', _vue.modelRichiesta.IdProvinciaNascita, 'Type:', typeof _vue.modelRichiesta.IdProvinciaNascita);
                console.log('IdComuneNascita:', _vue.modelRichiesta.IdComuneNascita, 'Type:', typeof _vue.modelRichiesta.IdComuneNascita);
                console.log('Full model:', JSON.stringify(_vue.modelRichiesta));

                // Invio diretto senza conferma
                if (typeof at_wait_message === 'function') {
                    at_wait_message("Operazione in corso...");
                }

                // Convert string IDs to integers before sending
                var requestData = JSON.parse(JSON.stringify(_vue.modelRichiesta));
                if (requestData.IdProvincia) requestData.IdProvincia = parseInt(requestData.IdProvincia);
                if (requestData.IdComune) requestData.IdComune = parseInt(requestData.IdComune);
                if (requestData.IdProvinciaNascita) requestData.IdProvinciaNascita = parseInt(requestData.IdProvinciaNascita);
                if (requestData.IdComuneNascita) requestData.IdComuneNascita = parseInt(requestData.IdComuneNascita);

                console.log('Request data after conversion:', requestData);

                apiCall('otp/nuovarichiesta', {
                    method: 'POST',
                    body: JSON.stringify(requestData)
                })
                    .then(response => {
                        if (!response.ok) {
                            throw new Error('Network response was not ok');
                        }
                        return response.json();
                    })
                    .then(data => {
                        if (typeof at_wait_message_stop === 'function') {
                            at_wait_message_stop();
                        }
                        var result = data.d ? JSON.parse(data.d) : data || {};
                        console.log("Sign Request: " + JSON.stringify(result));
                        if (result.Ok && result.Id) {
                            //alert('Richiesta inviata con successo');
                            document.getElementById("loading").classList.remove("d-none");
                            window.location.replace(window.location.origin + "/FirmaDigitale/riconoscimentoLiveID?incidentid=" + result.IncidentId);
                        } else if (result.NamirialNOK) {
                            document.getElementById("loading").classList.add("d-none");
                            alert('Segnalazione Namirial: ' + result.Message);
                            window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                        } else {
                            document.getElementById("loading").classList.add("d-none");
                            alert('Segnalazione: Richiesta inviata con errori: ' + result.Message);
                        }
                    })
                    .catch(error => {
                        if (typeof at_wait_message_stop === 'function') {
                            at_wait_message_stop();
                        }
                        document.getElementById("loading").classList.add("d-none");
                        console.error('Error submitting request:', error);
                        alert('Errore durante l\'invio della richiesta');
                    });
            },
            confirm_OLD: function () {
                var _vue = this;

                // Validazione usando HTML5 form validation
                var form = document.querySelector('.needs-validation');
                if (!form.checkValidity()) {
                    form.classList.add('was-validated');
                    alert('Per favore compila tutti i campi obbligatori');
                    return;
                }

                // Validazione aggiuntiva dei campi base
                if (!this.modelRichiesta.TipoDocumento ||
                    !this.modelRichiesta.NumeroDocumento ||
                    !this.modelRichiesta.Nome ||
                    !this.modelRichiesta.Cognome ||
                    !this.modelRichiesta.Email ||
                    !this.modelRichiesta.Cellulare) {

                    alert('Compilare almeno i campi base obbligatori');
                    return;
                }

                // Debug: Log what we're about to send
                console.log('=== SENDING REQUEST ===');
                console.log('IdProvincia:', _vue.modelRichiesta.IdProvincia, 'Type:', typeof _vue.modelRichiesta.IdProvincia);
                console.log('IdComune:', _vue.modelRichiesta.IdComune, 'Type:', typeof _vue.modelRichiesta.IdComune);
                console.log('IdProvinciaNascita:', _vue.modelRichiesta.IdProvinciaNascita, 'Type:', typeof _vue.modelRichiesta.IdProvinciaNascita);
                console.log('IdComuneNascita:', _vue.modelRichiesta.IdComuneNascita, 'Type:', typeof _vue.modelRichiesta.IdComuneNascita);
                console.log('Full model:', JSON.stringify(_vue.modelRichiesta));

                // Invio diretto senza conferma
                if (typeof at_wait_message === 'function') {
                    at_wait_message("Operazione in corso...");
                }

                // Convert string IDs to integers before sending
                var requestData = JSON.parse(JSON.stringify(_vue.modelRichiesta));
                if (requestData.IdProvincia) requestData.IdProvincia = parseInt(requestData.IdProvincia);
                if (requestData.IdComune) requestData.IdComune = parseInt(requestData.IdComune);
                if (requestData.IdProvinciaNascita) requestData.IdProvinciaNascita = parseInt(requestData.IdProvinciaNascita);
                if (requestData.IdComuneNascita) requestData.IdComuneNascita = parseInt(requestData.IdComuneNascita);

                console.log('Request data after conversion:', requestData);

                apiCall('otp/nuovarichiesta', {
                    method: 'POST',
                    body: JSON.stringify(requestData)
                })
                .then(response => {
                    if (!response.ok) {
                        throw new Error('Network response was not ok');
                    }
                    return response.json();
                })
                .then(data => {
                    if (typeof at_wait_message_stop === 'function') {
                        at_wait_message_stop();
                    }
                    var result = data.d ? JSON.parse(data.d) : data || {};
                    if (result.Ok && result.Id) {
                        alert('Richiesta inviata con successo');
                        window.location.replace(window.location.origin + "/FirmaDigitale/riconoscimentoLiveID?id=" + result.dispFirma);
                    } else if (result.NamirialNOK) {
                        alert('Segnalazione Namirial: ' + result.Message);
                        window.location.replace(window.location.origin + "/ar/otp/richiesteutente");
                    } else {
                        alert('Segnalazione: Richiesta inviata con errori: ' + result.Message);
                    }
                })
                .catch(error => {
                    if (typeof at_wait_message_stop === 'function') {
                        at_wait_message_stop();
                    }
                    console.error('Error submitting request:', error);
                    alert('Errore durante l\'invio della richiesta');
                });
            }
        }

    });


});