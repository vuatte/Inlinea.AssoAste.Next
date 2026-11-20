/*
 * ApiCaller v.3.0
 *
 * Copyright (C) Astetelematiche
 *
 */

(function ($, $AuthJWT, $AT_Urls, $AT_User, global, manager) {

    if (typeof ($) !== "function") {
        throw "'JQuery' undefined"
    }
    if (typeof ($AT_Urls) == "undefined") {
        throw "'AT_Urls' undefined"
    }
    if (typeof ($AuthJWT) == "undefined") {
        throw "'AuthJWT' undefined"
    }

    global.ApiCaller = manager($, $AuthJWT, $AT_Urls, $AT_User);

}(window.jQuery, window.AuthJWT, window.AT_Urls, window.AT_User, window, function ($, $AuthJWT, $AT_Urls, $AT_User) {

    if (!$AT_Urls.ApiUrlApiWeb.endsWith("/")) {
        $AT_Urls.ApiUrlApiWeb = $AT_Urls.ApiUrlApiWeb + '/';
    }

    var currentToken = null;
    var expiresIn = null;

    // *** Default settings ***
    var _default = {

        api: '',

        domain: {
            url: $AT_Urls.ApiUrlApiWeb,
            crossDomain: true
        },

        params: {},

        authentication: {
            apply: true,

            innerTokenFactory: {
                apply: true,                // usa la factory per il token interna (AuthJWT); è alternativo a customToken
                accessKey: null,            // guid per guest-auth
                accessId: null,             // per cross-auth
                refreshToken: true,
                expirePolicy: {
                    redirectLogin: true,
                    onExpire: null          // callback: () => void
                }
            },

            customToken: {
                apply: false,               // usa la factory custom per il token (customToken.factory()); è alternativo a innerTokenFactory
                factory: null               // () => then(token).catch(jqXHR, textStatus, errorThrown)
            },

            // callback: () => void al verificarsi di un 403
            onForbidden: null,              

            // callback: () => void al verificarsi di un 401
            onUnauthorized: () => {
                window.location.replace(_getLoginUrl());
            }            

        },

        // i wait e retry si applicano nei casi di timeout o readyState < 4
        // non si applicano in caso di 401, 403, 404 e 500
        retryPolicy: {
            apply: false,
            maxAttempts: 3,
            waitMls: 500
        },

        retryAttempts: 0,

        done: null,      // callback: (response) => void
        fail: null,       // callback: (httpcode,error) => void

        timeout: 0,                      // per ajax di default è 0 (non scade mai)

        errorLogName: 'apiweb',

        addMessageID: false // Aggiunge l'header "messageId" con un guid unico alla richiesta
    }

    // *** Url login ***
    var _getLoginUrl = function () {
        return ($AT_Urls.Login + '?ReturnUrl=' + encodeURIComponent(window.location.pathname));
    }

    // *** GUID ***
    var _getMessageID = function() {
        function s4() {
            return Math.floor((1 + Math.random()) * 0x10000)
                .toString(16)
                .substring(1);
        }
        return s4() + s4() + '-' + s4() + '-' + s4() + '-' +
            s4() + '-' + s4() + s4() + s4();
    }


    // *** Chiamata ajax con eventuale lettura del token jwt ***
    var _ApiCall = function (verb, settings, async) {

        settings.domain = settings.domain || _default.domain;
        settings.authentication = settings.authentication || _default.authentication;
        settings.authentication.innerTokenFactory = settings.authentication.innerTokenFactory || _default.authentication.innerTokenFactory;
        settings.authentication.innerTokenFactory.expirePolicy = settings.authentication.innerTokenFactory.expirePolicy || _default.authentication.innerTokenFactory.expirePolicy;
        settings.authentication.customToken = settings.authentication.customToken || _default.authentication.customToken;
        settings.errorLogName = settings.errorLogName || _default.errorLogName;
        settings.retryPolicy = settings.retryPolicy || _default.retryPolicy;
        settings.retryAttempts = settings.retryAttempts || _default.retryAttempts;

        if (settings.authentication.apply) {
            if (!settings.authentication.innerTokenFactory.apply && !settings.authentication.customToken.apply) {
                throw "auth token factory not defined"
            }


        }

        if (settings.api.startsWith("/")) {
            settings.api = settings.api.substring(1);
        }

        var params = {};

        if (verb === 'GET') {
            params = {
                type: 'GET',
                async: async,
                url: settings.domain.url + settings.api,
                contentType: 'application/json; charset=utf-8',
                dataType: 'json',
                crossDomain: settings.domain.crossDomain,
                timeout: settings.timeout,
                beforeSend: (xhr) => {
                    if (settings.authentication.apply)
                        xhr.setRequestHeader('Authorization', 'Bearer ' + currentToken);
                    xhr.setRequestHeader('Content-Type', 'application/json');
                    if (settings.addMessageID) {
                        // Aggiunge un header con un guid unico alla richiesta
                        xhr.setRequestHeader('Message-ID', _getMessageID());
                    }
                }
            }
        } else if (verb === 'POST') {
            params = {
                type: 'POST',
                async: async,
                url: settings.domain.url + settings.api,
                contentType: 'application/json; charset=utf-8',
                dataType: 'json',
                crossDomain: settings.domain.crossDomain,
                timeout: settings.timeout,
                data: JSON.stringify(settings.params),
                beforeSend: (xhr) => {
                    if (settings.authentication.apply)
                        xhr.setRequestHeader('Authorization', 'Bearer ' + currentToken);
                    xhr.setRequestHeader('Content-Type', 'application/json');
                    if (settings.addMessageID) {
                        // Aggiunge un header con un guid unico alla richiesta
                        xhr.setRequestHeader('Message-ID', _getMessageID());
                    }
                }
            };
        } else if (verb === 'POSTFILE') {
            params = {
                type: 'POST',
                async: async,
                url: settings.domain.url + settings.api,
                crossDomain: settings.domain.crossDomain,
                timeout: settings.timeout,
                processData: false,
                contentType: false,
                data: settings.params,
                beforeSend: (xhr) => {
                    if (settings.authentication.apply)
                        xhr.setRequestHeader('Authorization', 'Bearer ' + currentToken);
                    if (settings.addMessageID) {
                        // Aggiunge un header con un guid unico alla richiesta
                        xhr.setRequestHeader('Message-ID', _getMessageID());
                    }
                }
            }
        }

        if (!settings.authentication.apply) {
            // Nessuna autenticazione
            $.ajax(params).done((response) => {
                _ApiDone(settings, response);
            }).fail((jqXHR, textStatus, errorThrown) => {
                _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
            });
        } else {
            // Con autenticazione
            if (async) {
                if (settings.authentication.innerTokenFactory.apply) {
                    // Request asincrona
                    $AuthJWT.GetTokenAsync(settings.authentication.innerTokenFactory.refreshToken, settings.authentication.innerTokenFactory.accessKey, settings.authentication.innerTokenFactory.accessId)
                        .then((tokenJwt) => {
                            currentToken = tokenJwt.Token;
                            expiresIn = Date.parse(tokenJwt.Expire);
                            if ((currentToken == "" || currentToken == null) || ((expiresIn - Date.now()) <= 0)) {
                                if (settings.authentication.innerTokenFactory.expirePolicy.redirectLogin) {
                                    window.location.replace(_getLoginUrl());
                                } else if (typeof settings.authentication.innerTokenFactory.expirePolicy.onExpire === 'function') {
                                    settings.authentication.innerTokenFactory.expirePolicy.onExpire();
                                }
                            } else {
                                $.ajax(params).done((response) => {
                                    _ApiDone(settings, response);
                                }).fail((jqXHR, textStatus, errorThrown) => {
                                    _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
                                });
                            }
                        })
                        .catch((jqXHR, textStatus, errorThrown) => {
                            _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
                        })
                } else if (settings.authentication.customToken.apply) {
                    settings.authentication.customToken.factory().then((tokenJwt) => {
                        currentToken = tokenJwt;
                        $.ajax(params).done((response) => {
                            _ApiDone(settings, response);
                        }).fail((jqXHR, textStatus, errorThrown) => {
                            _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
                        });
                    })
                        .catch((jqXHR, textStatus, errorThrown) => {
                            _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
                        })
                }
            } else {
                if (settings.authentication.innerTokenFactory.apply) {
                    // Request sincrona
                    var tokenJwt = $AuthJWT.GetToken(settings.authentication.innerTokenFactory.refreshToken, settings.authentication.innerTokenFactory.accessKey, settings.authentication.innerTokenFactory.accessId);
                    currentToken = tokenJwt.Token;
                    expiresIn = Date.parse(tokenJwt.Expire);
                    if ((currentToken == "" || currentToken == null) || ((expiresIn - Date.now()) <= 0)) {
                        if (settings.authentication.innerTokenFactory.expirePolicy.redirectLogin) {
                            window.location.replace(_getLoginUrl());
                        } else if (typeof settings.authentication.innerTokenFactory.expirePolicy.onExpire === 'function') {
                            settings.authentication.innerTokenFactory.expirePolicy.onExpire();
                        }
                    } else {
                        $.ajax(params).done((response) => {
                            _ApiDone(settings, response);
                        }).fail((jqXHR, textStatus, errorThrown) => {
                            _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
                        });
                    }
                } else if (settings.authentication.customToken.apply) {
                    settings.authentication.customToken.factory().then((tokenJwt) => {
                        currentToken = tokenJwt;
                        $.ajax(params).done((response) => {
                            _ApiDone(settings, response);
                        }).fail((jqXHR, textStatus, errorThrown) => {
                            _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
                        });
                    })
                        .catch((jqXHR, textStatus, errorThrown) => {
                            _ApiFailurePolicy(verb, settings, async, jqXHR, textStatus, errorThrown);
                        })
                }
            }
        }
    };

    // *** Funzione al "done" della chiamata ajax ***
    var _ApiDone = function (settings, response) {
        if (typeof settings.done === 'function') {
            settings.done(response);
        }
    }

    // *** Funzione al "fail" della chiamata ajax ***
    var _ApiFailurePolicy = function (verb, settings, async, jqXHR, textStatus, errorThrown) {
        let _jqXHR = JSON.stringify(jqXHR);
        if (jqXHR.status == 400) {
            _LogError(settings, 'Bad request (400) - ' + _jqXHR);
            if (typeof settings.fail === 'function') {
                settings.fail('Bad request (400)');
            }
        } else if (jqXHR.status == 401) {
            _LogWarning(settings, 'Unauthorized (401) - ' + _jqXHR);
            if (typeof settings.authentication.onUnauthorized === 'function') {
                settings.authentication.onUnauthorized();
            } else {
                if (typeof settings.fail === 'function') {
                    settings.fail('Unauthorized (401)');
                }
            }
        } else if (jqXHR.status == 403) {
            _LogError(settings, 'Forbidden (403) - ' + _jqXHR);
            if (typeof settings.authentication.onForbidden === 'function') {
                settings.authentication.onForbidden();
            } else {
                if (typeof settings.fail === 'function') {
                    settings.fail('Forbidden (403)');
                }
            }
        } else if (jqXHR.status == 404) {
            _LogError(settings, 'Not found (404) - ' + _jqXHR);
            if (typeof settings.fail === 'function') {
                settings.fail('Not found (404)');
            }
        } else {
            if (jqXHR.readyState < 4 || textStatus == 'timeout') {
                let _innerError = textStatus == 'timeout' ? 'Timeout' : 'readyState: ' + jqXHR.readyState.toString();
                // Response non arrivata completamente o request non partita o timeout
                if (settings.retryPolicy.apply) {
                    // retry
                    settings.retryAttempts++;
                    if (settings.retryAttempts <= settings.retryPolicy.maxAttempts) {
                        setTimeout(_ApiCall, settings.retryPolicy.waitMls, verb, settings, async);
                    } else {
                        if (typeof settings.fail === 'function') {                            
                            settings.fail(_innerError);
                        }
                    }
                } else {
                    if (typeof settings.fail === 'function') {                        
                        settings.fail(_innerError);
                    }
                }
            } else {
                let _innerError = null;
                let _guid = null;
                if (jqXHR.responseJSON) {
                    if (jqXHR.responseJSON.guid) {
                        if (jqXHR.responseJSON.guid != '') {
                            _guid = jqXHR.responseJSON.guid;
                            _innerError = '<strong>Guid</strong>: ' + jqXHR.responseJSON.guid + '</br><strong>Error</strong>: ' + jqXHR.responseJSON.error + '</br><strong>Stack trace</strong>: ' + jqXHR.responseJSON.stackTrace;
                        }
                    }
                }
                let _error = 'jqXHR: ' + _jqXHR + "; ";
                if (textStatus) {
                    _error = _error + 'textStatus: ' + textStatus + "; "
                }
                if (errorThrown) {
                    _error = _error + 'errorThrown: ' + errorThrown + "; "
                }
                if (settings.retryPolicy.apply) {
                    _error = _error + 'retryAttempts: ' + settings.retryAttempts.toString() + "; ";
                }
                // Se non c'è un guid allora logga l'errore altirmenti ha già loggato "CustomErrorHandlingMiddleware" lato server
                if (_guid == null)
                    _LogError(settings, _error);

                if (typeof settings.fail === 'function') {
                    settings.fail(_innerError ? _innerError : _error, _guid);
                }
            }

        }
    }

    // *** Log warning ***
    var _LogWarning = function (settings, error) {
        _Log('warning', settings, error);
    }

    // *** Log errore ***
    var _LogError = function (settings, error) {
        _Log('error', settings, error);
    }

    // *** Log generico ***
    var _Log = function (level,settings, error) {
        let _apiLog = 'logjs/' + settings.errorLogName + '/log';
        if (!settings.api.includes(_apiLog)) {
            var params = {
                Level: level,
                Message: 'Apicaller fail (' + settings.api + ') - ' + error,
                Url: window.location.pathname,
                Time: new Date().toISOString(),
                LogInfo: {
                    idana: null,
                    idv: null,
                    pin: null
                }
            }
            _ApiCall(
                'POST',
                {
                    api: _apiLog,
                    params: params,
                    authentication: {
                        apply: false
                    }
                },
                true)
        }
    }

    return {
        Get: (settings) => {
            _ApiCall('GET', settings, false);
        },
        Post: (settings) => {
            _ApiCall('POST', settings, false);
        },
        PostFile: (settings) => {
            _ApiCall('POSTFILE', settings, false);
        },
        GetAsync: (settings) => {
            _ApiCall('GET', settings, true);
        },
        PostAsync: (settings) => {
            _ApiCall('POST', settings, true);
        },
        PostFileAsync: (settings) => {
            _ApiCall('POSTFILE', settings, true);
        }
    };

}));