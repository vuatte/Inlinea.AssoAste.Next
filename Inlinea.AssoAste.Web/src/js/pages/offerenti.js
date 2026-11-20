$(document).ready(function () {

    var TIPO_PERSONA_FISICA = 806350000;
    var TIPO_PERSONA_GIURIDICA = 806350001;
    var TIPO_ENTI_COLLETTIVI = 806350002;

    var TITOLO_A_TITOLO_PERSONALE = 806350000;
    var TITOLO_RAPPRESENTANTE_LEGALE = 806350001;
    var TITOLO_PERSONA_DA_NOMINARE = 806350002;
    var TITOLO_PROCURATORE = 806350003;
    var TITOLO_TUTORE_LEGALE = 806350004;
    var TITOLO_ALTRO = 806350005;

    var _province = (function () {
        try {
            var opts = document.querySelectorAll('#province-source option');
            if (!opts || !opts.length) return [];
            return Array.prototype.slice.call(opts).map(function (o) {
                return {
                    id: parseInt(o.getAttribute('data-id'), 10),
                    descrizione: o.value,
                    sigla: o.getAttribute('data-sigla') || '',
                    regione: o.getAttribute('data-regione') || ''
                };
            });
        } catch (e) { return []; }
    })();


    var _regioni = (function () {
        try {
            var opts = document.querySelectorAll('#regioni-source option');
            if (!opts || !opts.length) return [];
            return Array.prototype.slice.call(opts).map(function (o) {
                return {
                    id: parseInt(o.getAttribute('data-id'), 10),
                    descrizione: o.value
                };
            });
        } catch (e) { return []; }
    })();


    var _stati = (function () {
        try {
            var opts = document.querySelectorAll('#nazioni-source option');
            if (!opts || !opts.length) return [];
            return Array.prototype.slice.call(opts).map(function (o) {
                return {
                    id: parseInt(o.getAttribute('data-id'), 10),
                    descrizione: o.value,
                };
            });
        } catch (e) { return []; }
    })();

    var vm = new Vue({
        el: '#vue-offerenti',

        data: {
            incidentId: window.offerentiConfig ? window.offerentiConfig.incidentId : null,
            presentatoreData: window.offerentiConfig ? window.offerentiConfig.presentatoreData : null,
            isReadOnly: window.offerentiConfig ? !!window.offerentiConfig.isReadOnly : false,
            province: _province,
            stati: _stati,
            regioni: _regioni,
            offerenti: [],
            loading: false,
            allegatiPerOfferente: window.offerentiConfig ? (window.offerentiConfig.allegatiPerOfferente || {}) : {}
        },

        computed: {
            totalQuota: function () {
                return this.offerenti.reduce(function (acc, o) {
                    return acc + (parseFloat(o.var_quota) || 0);
                }, 0);
            },
            quotaValid: function () {
                return this.offerenti.length === 0 || Math.abs(this.totalQuota - 100) < 0.01;
            }
        },

        mounted: function () {
            this.loadOfferenti();
        },

        methods: {
            // Converte una data restituita dal CRM (es. "MM/dd/yyyy HH:mm:ss" o "yyyy-MM-dd...")
            // nel formato "yyyy-MM-dd" richiesto da <input type="date">.
            _toDateInputValue: function (value) {
                if (!value) return '';
                var isoMatch = /^(\d{4})-(\d{2})-(\d{2})/.exec(value);
                if (isoMatch) return isoMatch[1] + '-' + isoMatch[2] + '-' + isoMatch[3];
                var usMatch = /^(\d{1,2})\/(\d{1,2})\/(\d{4})/.exec(value);
                if (usMatch) {
                    var mm = usMatch[1].padStart(2, '0');
                    var dd = usMatch[2].padStart(2, '0');
                    return usMatch[3] + '-' + mm + '-' + dd;
                }
                return '';
            },

            provinceNascitaFiltered: function (index) {
                if (this.offerenti[index]) {
                    var reg = this.offerenti[index].var_regione_nascita;
                    return this.province.filter(function (x) { return x.regione == reg; });
                }

                return this.province;
            },
            isStatoEstero: function (stato) {
                if (stato && stato.toUpperCase() != 'ITALIA') {
                    return true;
                }

                return false;
            },
            loadOfferenti: function () {
                var self = this;
                if (!self.incidentId) return;
                self.loading = true;
                fetch('/Offerente/GetOfferenti?incidentId=' + encodeURIComponent(self.incidentId))
                    .then(function (r) { return r.json(); })
                    .then(function (data) {
                        if (data.success) {
                            self.offerenti = (data.data || []).map(function (o) {
                                return Object.assign({}, o, {
                                    var_data_nascita: self._toDateInputValue(o.var_data_nascita),
                                    _dirty: false, _error: null, _open: false, _stessiDati: false, _coniugatoComunione: false, _escludiComunione: false, _comuniResidenza: [], _comuniDomicilio: [], _comuniNascita: []
                                });
                            });
                            self.offerenti.forEach(function (o, idx) {
                                self.loadComuniForOfferente(idx);
                            });
                            if (self.offerenti.length === 0) {
                                self.offerenti.push({
                                    Id: null,
                                    var_tipo_offerente: TIPO_PERSONA_FISICA,
                                    var_nazione_nascita: 'Italia',
                                    var_nazione_residenza: 'Italia',
                                    var_nazione_domicilio: 'Italia',
                                    var_paese_cittadinanza: 'Italia',
                                    _dirty: true,
                                    _error: null,
                                    _open: true,
                                    _stessiDati: false,
                                    _coniugatoComunione: false,
                                    _escludiComunione: false,
                                    _comuniResidenza: [],
                                    _comuniDomicilio: [],
                                    _comuniNascita: []
                                });
                            }
                        }
                        self.loading = false;
                    })
                    .catch(function (err) { console.error('loadOfferenti error:', err); self.loading = false; });
            },

            addOfferente: function () {
                var incomplete = this.offerenti.find(function (o) { return o._dirty || !o.Id; });
                if (incomplete) {
                    alert('Salva l\'offerente corrente prima di aggiungerne uno nuovo.');
                    return;
                }
                this.offerenti.push({
                    Id: null,
                    var_tipo_offerente: TIPO_PERSONA_FISICA,
                    var_nazione_nascita: 'Italia',
                    var_nazione_residenza: 'Italia',
                    var_nazione_domicilio: 'Italia',
                    var_paese_cittadinanza: 'Italia',
                    _dirty: true,
                    _error: null,
                    _open: true,
                    _stessiDati: false,
                    _coniugatoComunione: false,
                    _escludiComunione: false,
                    _comuniResidenza: [],
                    _comuniDomicilio: [],
                    _comuniNascita: [],
                    _accordionResidenzaOpen: false,
                    _accordionDomicilioOpen: false,
                    _accordionContattiOpen: false,
                    _accordionAltriDatiOpen: false,
                });
            },

            toggleStessiDati: function (index) {
                var o = this.offerenti[index];
                var checked = !o._stessiDati;
                var aggiornamenti = { _stessiDati: checked, _dirty: true };
                aggiornamenti._comuniResidenza = [];
                aggiornamenti._comuniDomicilio = [];
                aggiornamenti._comuniNascita = [];
                if (checked && this.presentatoreData) {
                    var p = this.presentatoreData;
                    aggiornamenti.var_nome = p.firstName || '';
                    aggiornamenti.var_cognome = p.lastName || '';
                    aggiornamenti.var_codice_fiscale = p.fiscalCode || '';
                    aggiornamenti.var_email = p.email || '';
                    aggiornamenti.var_numero_cellulare = p.mobilePhone || '';
                    aggiornamenti.var_telefono_fisso = p.telephone || '';
                    aggiornamenti.var_indirizzo_residenza = p.address || '';
                    aggiornamenti.var_comune_residenza = p.comune || '';
                    aggiornamenti.var_cap_residenza = p.cap || '';
                    aggiornamenti.var_provincia_residenza = p.provincia || '';
                } else {
                    aggiornamenti.var_nome = '';
                    aggiornamenti.var_cognome = '';
                    aggiornamenti.var_codice_fiscale = '';
                    aggiornamenti.var_email = '';
                    aggiornamenti.var_numero_cellulare = '';
                    aggiornamenti.var_telefono_fisso = '';
                    aggiornamenti.var_indirizzo_residenza = '';
                    aggiornamenti.var_comune_residenza = '';
                    aggiornamenti.var_cap_residenza = '';
                    aggiornamenti.var_provincia_residenza = '';
                }
                Vue.set(this.offerenti, index, Object.assign({}, o, aggiornamenti));
                if (checked && this.presentatoreData && this.presentatoreData.provincia) {
                    this.loadComuniForOfferente(index);
                }
            },

            toggleOpen: function (index) {
                var o = this.offerenti[index];
                Vue.set(this.offerenti, index, Object.assign({}, o, { _open: !o._open }));
            },

            toggleInnerPannelOpen: function (idPanel, index, actualState) {
                if (document.getElementById(idPanel).getElementsByClassName('accordion-body')[0].style.display=='block')
                    document.getElementById(idPanel).getElementsByClassName('accordion-body')[0].setAttribute('style', 'display:none');
                else
                    document.getElementById(idPanel).getElementsByClassName('accordion-body')[0].setAttribute('style', 'display:block');


                this.offerenti[index]['_' + idPanel.split('_')[0] + 'Open'] = !actualState;

            },

            markDirty: function (index) {
                var o = this.offerenti[index];
                if (!o._dirty) Vue.set(this.offerenti, index, Object.assign({}, o, { _dirty: true }));
            },

            _getIdProvincia: function (descrizione) {
                if (!descrizione) return null;
                var prov = this.province.find(function (p) { return p.descrizione === descrizione; });
                return prov ? prov.id : null;
            },

            _getRegioneByProvincia: function (descrizione) {
                if (!descrizione) return '';
                var prov = this.province.find(function (p) { return p.descrizione === descrizione; });
                return prov ? (prov.regione || '') : '';
            },

            _fetchComuni: function (idProvincia, callback) {
                fetch('/AcquistoProdotti/GetComuniByProvincia?idProvincia=' + idProvincia)
                    .then(function (r) { return r.json(); })
                    .then(function (data) { callback(data.map(function (c) { return c.value; })); })
                    .catch(function () { callback([]); });
            },

            loadComuniForOfferente: function (index) {
                var self = this;
                var o = self.offerenti[index];

                // Auto-fill regione se mancante ma la provincia è valorizzata
                var patch = {};
                if (o.var_provincia_residenza && !o.var_regione_residenza)
                    patch.var_regione_residenza = self._getRegioneByProvincia(o.var_provincia_residenza);
                if (o.var_provincia_nascita && !o.var_regione_nascita)
                    patch.var_regione_nascita = self._getRegioneByProvincia(o.var_provincia_nascita);
                if (o.var_provincia_domicilio && !o.var_regione_domicilio)
                    patch.var_regione_domicilio = self._getRegioneByProvincia(o.var_provincia_domicilio);
                if (Object.keys(patch).length)
                    Vue.set(self.offerenti, index, Object.assign({}, o, patch));

                var toLoad = [
                    { desc: o.var_provincia_residenza, key: '_comuniResidenza' },
                    { desc: o.var_provincia_domicilio, key: '_comuniDomicilio' },
                    { desc: o.var_provincia_nascita, key: '_comuniNascita' }
                ];
                toLoad.forEach(function (item) {
                    var id = self._getIdProvincia(item.desc);
                    if (!id) return;
                    self._fetchComuni(id, function (comuni) {
                        var o2 = self.offerenti[index];
                        var update = {};
                        update[item.key] = comuni;
                        Vue.set(self.offerenti, index, Object.assign({}, o2, update));
                    });
                });
            },

            onProvinciaResidenzaChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                var desc = o.var_provincia_residenza;
                Vue.set(self.offerenti, index, Object.assign({}, o, { _dirty: true, var_comune_residenza: '', _comuniResidenza: [] }));
                var id = self._getIdProvincia(desc);
                if (!id) return;
                self._fetchComuni(id, function (comuni) {
                    var o2 = self.offerenti[index];
                    Vue.set(self.offerenti, index, Object.assign({}, o2, { _comuniResidenza: comuni }));
                });
            },

            provinceResidenzaFiltered: function (index) {
                if (this.offerenti[index]) {
                    var reg = this.offerenti[index].var_regione_residenza;
                    return this.province.filter(function (x) { return x.regione == reg; });
                }

                return this.province;
            },

            onRegioneResidenzaChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                Vue.set(self.offerenti, index, Object.assign({}, o, { _dirty: true, var_provincia_residenza: '', var_comune_residenza: '', _comuniResidenza: [] }));
            },

            onNazioneResidenzaChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                var update = { _dirty: true };
                if (self.isStatoEstero(o.var_nazione_residenza)) {
                    update.var_regione_residenza = '';
                    update.var_provincia_residenza = '';
                    update._comuniResidenza = [];
                } else {
                    update.var_comune_residenza = '';
                }
                Vue.set(self.offerenti, index, Object.assign({}, o, update));
            },

            onProvinciaDomicilioChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                var desc = o.var_provincia_domicilio;
                Vue.set(self.offerenti, index, Object.assign({}, o, { _dirty: true, var_comune_domicilio: '', _comuniDomicilio: [] }));
                var id = self._getIdProvincia(desc);
                if (!id) return;
                self._fetchComuni(id, function (comuni) {
                    var o2 = self.offerenti[index];
                    Vue.set(self.offerenti, index, Object.assign({}, o2, { _comuniDomicilio: comuni }));
                });
            },

            provinceDomicilioFiltered: function (index) {
                if (this.offerenti[index]) {
                    var reg = this.offerenti[index].var_regione_domicilio;
                    return this.province.filter(function (x) { return x.regione == reg; });
                }

                return this.province;
            },

            onRegioneDomicilioChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                Vue.set(self.offerenti, index, Object.assign({}, o, { _dirty: true, var_provincia_domicilio: '', var_comune_domicilio: '', _comuniDomicilio: [] }));
            },

            onNazioneDomicilioChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                var update = { _dirty: true };
                if (self.isStatoEstero(o.var_nazione_domicilio)) {
                    update.var_regione_domicilio = '';
                    update.var_provincia_domicilio = '';
                    update._comuniDomicilio = [];
                } else {
                    update.var_comune_domicilio = '';
                }
                Vue.set(self.offerenti, index, Object.assign({}, o, update));
            },

            onProvinciaNascitaChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                var desc = o.var_provincia_nascita;
                Vue.set(self.offerenti, index, Object.assign({}, o, { _dirty: true, var_citta_nascita: '', _comuniNascita: [] }));
                var id = self._getIdProvincia(desc);
                if (!id) return;
                self._fetchComuni(id, function (comuni) {
                    var o2 = self.offerenti[index];
                    Vue.set(self.offerenti, index, Object.assign({}, o2, { _comuniNascita: comuni }));
                });
            },

            onRegioneNascitaChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                Vue.set(self.offerenti, index, Object.assign({}, o, { _dirty: true, var_provincia_nascita: '', var_citta_nascita: '', _comuniNascita: [] }));
            },

            onNazioneNascitaChange: function (index) {
                var self = this;
                var o = self.offerenti[index];
                var update = { _dirty: true };
                if (self.isStatoEstero(o.var_nazione_nascita)) {
                    update.var_regione_nascita = '';
                    update.var_provincia_nascita = '';
                    update._comuniNascita = [];
                } else {
                    update.var_citta_nascita = '';
                }
                Vue.set(self.offerenti, index, Object.assign({}, o, update));
            },

            validateOfferente: function (o) {
                var required = [
                    { field: 'var_tipo_offerente', label: 'Tipo Offerente' },
                    { field: 'var_nome', label: 'Nome' },
                    { field: 'var_cognome', label: 'Cognome' },
                    //{ field: 'var_nazione_nascita', label: 'Nazione di nascita' },
                    //{ field: 'var_paese_cittadinanza', label: 'Paese di cittadinanza' },
                    { field: 'var_titolo_offerente', label: 'Titolo Offerente' },
                    { field: 'var_diritto', label: 'Diritto' },
                    { field: 'var_quota', label: 'Quota' },
                    //{ field: 'var_indirizzo_residenza', label: 'Indirizzo residenza' },
                    //{ field: 'var_civico_residenza', label: 'Civico residenza' },
                    //{ field: 'var_cap_residenza', label: 'CAP residenza' },
                    //{ field: 'var_nazione_residenza', label: 'Nazione residenza' }
                ];

                /*
                if (this.isStatoEstero(o.var_nazione_nascita)) {
                    required.push({ field: 'var_citta_nascita', label: 'Citta di nascita (Estero)' });
                } else {
                    required.push({ field: 'var_regione_nascita', label: 'Regione di nascita' });
                    required.push({ field: 'var_provincia_nascita', label: 'Provincia di nascita' });
                }

                if (this.isStatoEstero(o.var_nazione_residenza)) {
                    required.push({ field: 'var_comune_residenza', label: 'Comune di residenza (Estero)' });
                } else {
                    required.push({ field: 'var_regione_residenza', label: 'Regione residenza' });
                    required.push({ field: 'var_provincia_residenza', label: 'Provincia residenza' });
                }
                */

                var missing = required.filter(function (r) {
                    var v = o[r.field];
                    return v === null || v === undefined || v === '';
                });
                return missing.length === 0 ? null
                    : 'Campi obbligatori mancanti: ' + missing.map(function (r) { return r.label; }).join(', ') + '.';
            },

            resetOfferente: function (index) {
                var o = this.offerenti[index];
                if (o.Id && !confirm('Cancellare tutti i dati inseriti per questo offerente?')) return;
                Vue.set(this.offerenti, index, Object.assign({}, o, {
                    var_tipo_offerente: TIPO_PERSONA_FISICA,
                    var_nome: '', var_cognome: '', var_codice_fiscale: '',
                    var_data_nascita: '', var_citta_nascita: '', var_provincia_nascita: '',
                    var_regione_nascita: '', var_nazione_nascita: 'Italia', var_paese_cittadinanza: 'Italia',
                    var_denominazione_ragione_sociale: '', var_partita_iva: '',
                    var_indirizzo_residenza: '', var_civico_residenza: '',
                    var_comune_residenza: '', var_provincia_residenza: '', var_regione_residenza: '', var_cap_residenza: '', var_nazione_residenza: 'Italia',
                    var_indirizzo_domicilio: '', var_civico_domicilio: '',
                    var_comune_domicilio: '', var_provincia_domicilio: '', var_regione_domicilio: '', var_cap_domicilio: '', var_nazione_domicilio: 'Italia',
                    var_titolo_offerente: null, var_diritto: null, var_quota: null,
                    var_email: '', var_pec: '', var_telefono_fisso: '', var_numero_cellulare: '',
                    _dirty: true, _stessiDati: false, _coniugatoComunione: false, _escludiComunione: false,
                    _comuniResidenza: [], _comuniDomicilio: [], _comuniNascita: []
                }));
            },

            salvaOfferente: function (index) {
                var self = this;
                var o = self.offerenti[index];
                var err = self.validateOfferente(o);
                if (err) {
                    Vue.set(self.offerenti, index, Object.assign({}, o, { _error: err }));
                    return;
                }
                fetch('/Offerente/SalvaOfferente', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ offerente: o, incidentId: self.incidentId })
                })
                    .then(function (r) { return r.json(); })
                    .then(function (data) {
                        if (data.success) {
                            Vue.set(self.offerenti, index, Object.assign({}, o, {
                                Id: data.id || o.Id,
                                _dirty: false,
                                _error: null
                            }));
                        } else {
                            Vue.set(self.offerenti, index, Object.assign({}, o, { _error: data.message }));
                        }
                    })
                    .catch(function (err) {
                        console.error('salvaOfferente error:', err);
                        Vue.set(self.offerenti, index, Object.assign({}, o, { _error: 'Errore di rete.' }));
                    });
            },

            eliminaOfferente: function (index) {
                var self = this;
                if (self.isReadOnly) return;
                var o = self.offerenti[index];
                if (!o.Id) {
                    self.offerenti.splice(index, 1);
                    return;
                }
                if (!confirm('Eliminare definitivamente questo offerente?')) return;
                fetch('/Offerente/EliminaOfferente', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ id: o.Id, incidentId: self.incidentId })
                })
                    .then(function (r) { return r.json(); })
                    .then(function (data) {
                        if (data.success) {
                            self.offerenti.splice(index, 1);
                        } else {
                            Vue.set(self.offerenti, index, Object.assign({}, o, { _error: data.message }));
                        }
                    })
                    .catch(function (err) {
                        console.error('eliminaOfferente error:', err);
                        Vue.set(self.offerenti, index, Object.assign({}, o, { _error: 'Errore di rete.' }));
                    });
            },

            badgeClass: function (o) {
                if (o._error) return 'badge bg-danger';
                if (o._dirty || !o.Id) return 'badge bg-warning text-dark';
                return 'badge bg-success';
            },

            badgeLabel: function (o) {
                if (o._error) return '● Errore';
                if (o._dirty || !o.Id) return '● Da completare';
                return '● Salvato';
            },

            displayName: function (o, index) {
                if (o.var_tipo_offerente === TIPO_PERSONA_GIURIDICA || o.var_tipo_offerente === TIPO_ENTI_COLLETTIVI) {
                    return o.var_denominazione_ragione_sociale || ('Offerente ' + (index + 1));
                }
                var nome = [o.var_nome, o.var_cognome].filter(Boolean).join(' ');
                return nome || ('Offerente ' + (index + 1));
            },

            allegaToForKey: function (index, key) {
                var byOfferente = this.allegatiPerOfferente[String(index)];
                return byOfferente ? (byOfferente[key] || null) : null;
            },

            documentiAggiuntivi: function (offerente) {
                var tipo = offerente.var_tipo_offerente;
                var titolo = offerente.var_titolo_offerente;
                var docs = [];

                // Baseline per Tipo Offerente
                if (tipo === TIPO_PERSONA_FISICA) {
                    docs.push({ key: 'CFOfferente', label: "Codice fiscale dell'offerente", commento: '' });
                } else if (tipo === TIPO_PERSONA_GIURIDICA) {
                    docs.push({ key: 'CFOfferente', label: "Codice fiscale dell'offerente", commento: '' });
                    docs.push({ key: 'VisuraCamerale', label: 'Visura camerale', commento: 'con data non anteriore a 3 mesi' });
                } else if (tipo === TIPO_ENTI_COLLETTIVI) {
                    docs.push({ key: 'CFOfferente', label: "Codice fiscale dell'offerente", commento: '' });
                    docs.push({ key: 'AttoCostitutivoStatuto', label: 'Visura e/o atto costitutivo e statuto vigente', commento: 'con data non anteriore a 3 mesi' });
                }   

                // Aggiuntivi per Titolo Offerente
                if (titolo === TITOLO_A_TITOLO_PERSONALE && tipo === TIPO_PERSONA_FISICA) {
                    if (offerente._coniugatoComunione) {
                        docs.push({ key: 'CIConiuge', label: 'Documento di identità del coniuge', commento: '' });
                        docs.push({ key: 'CFConiuge', label: 'Codice fiscale del coniuge', commento: '' });
                        if (offerente._escludiComunione) {
                            docs.push({ key: 'DichiarazioneConiugeArt179', label: 'Dichiarazione del coniuge ex art. 179 c.c.', commento: '' });
                        }
                    }
                } else if (titolo === TITOLO_PERSONA_DA_NOMINARE) {
                    if (tipo === TIPO_PERSONA_FISICA || tipo === TIPO_PERSONA_GIURIDICA) {
                        docs.push({
                            key: 'ProcuraNotarile', label: 'Originale o copia autentica della procura notarile', commento: 'rilasciata nella forma dell’atto pubblico o della scrittura privata autenticata' });
                    } else if (tipo === TIPO_ENTI_COLLETTIVI) {
                        docs.push({ key: 'ProcuraNotarile', label: 'Originale o copia autentica della procura notarile', commento: 'rilasciata nella forma dell’atto pubblico o della scrittura privata autenticata' });
                    }
                } else if (titolo === TITOLO_RAPPRESENTANTE_LEGALE) {
                    if (tipo === TIPO_PERSONA_GIURIDICA) {
                        docs.push({ key: 'DeliberaAssembleare', label: 'Delibera assembleare e/o delibera del C.d.A.', commento: 'che autorizzi un soggetto interno alla società alla partecipazione alla vendita' });
                    } else if (tipo === TIPO_ENTI_COLLETTIVI) {
                        docs.push({ key: 'DeliberaAssembleare', label: 'Delibera dell\'organo collegiale preposto', commento: 'che autorizza il legale rappresentante alla partecipazione alla vendita' });
                    }
                } else if (titolo === TITOLO_TUTORE_LEGALE && tipo === TIPO_PERSONA_FISICA) {
                    docs.push({ key: 'CIFirmatario', label: 'Documento di identità del Tutore legale/ADS/Curatore', commento: '' });
                    docs.push({ key: 'CFFirmatario', label: 'Codice fiscale del Tutore legale/ADS/Curatore', commento: '' });
                    docs.push({ key: 'ProvvedimentoGiudiceTutelare', label: 'Autorizzazione del Giudice tutelare', commento: '' });
                } else if (titolo === TITOLO_PROCURATORE) {
                    if (tipo === TIPO_PERSONA_FISICA || tipo === TIPO_PERSONA_GIURIDICA) {
                        docs.push({ key: 'ProcuraNotarile', label: 'Originale o copia autentica della procura notarile', commento: 'rilasciata nella forma dell’atto pubblico o della scrittura privata autenticata' });
                    } else if (tipo === TIPO_ENTI_COLLETTIVI) {
                        docs.push({ key: 'DeliberaAssembleare', label: 'Delibera dell\'organo collegiale preposto', commento: 'che autorizza il legale rappresentante alla partecipazione alla vendita' });
                        docs.push({ key: 'ProcuraNotarile', label: 'Originale o copia autentica della procura notarile', commento: 'rilasciata nella forma dell’atto pubblico o della scrittura privata autenticata' });
                    }
                }
                // TITOLO_ALTRO (806350005): nessun documento aggiuntivo

                return docs;
            }
        }
    });

    window.offerentiVm = vm;
});
