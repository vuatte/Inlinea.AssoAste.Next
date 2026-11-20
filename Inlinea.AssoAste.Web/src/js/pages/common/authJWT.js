/*
 * AuthJWT v.1.0
 *
 * Copyright (C) Astetelematiche
 * 
 */

(function ($, $AT_Urls, global) {

    if (typeof ($) !== "function") {
        throw "'JQuery' undefined"
    }
    if (typeof ($AT_Urls) == "undefined") {
        throw "'AT_Urls' undefined"
    }

    if (!$AT_Urls.ApiUrlWebApp.endsWith("/")) {
        $AT_Urls.ApiUrlWebApp = $AT_Urls.ApiUrlWebApp + '/';
    }

    var tokenJWT = {
        accessToken: null,
        expiresIn: null,
        refreshToken: null
    }
    var _setToken = function (accessToken, expiresIn, refreshToken) {
        tokenJWT = {
            accessToken: accessToken,
            expiresIn: expiresIn,
            refreshToken: refreshToken
        };
        return tokenJWT;
    }
    var _getToken = function () {
        return tokenJWT;
    }

    global.AuthJWT = {

        GetTokenExpire: () => {
            var _tokenJWT = _getToken();
            return _tokenJWT.expiresIn;
        },

        GetTokenAsync: (refreshIfExiperd, accesskey, id) => {
            return new Promise((resolve, reject) => {
                var _tokenJWT = _getToken();
                if (_tokenJWT.accessToken) {
                    // Token già letto in precedenza...
                    var _expiresIn = Date.parse(_tokenJWT.expiresIn);
                    if (refreshIfExiperd && ((_expiresIn - Date.now()) <= 0)) {
                        // se token scaduto si chiede il refresh
                        AuthJWT.RefreshTokenAsync().then((token) => {
                            resolve(token);
                        }).catch((jqXHR, textStatus, errorThrown) => {
                            reject(jqXHR, textStatus, errorThrown);
                        });
                    } else {
                        // token non ancora scaduto
                        resolve({ Token: _tokenJWT.accessToken, Expire: _tokenJWT.expiresIn, RefreshToken: _tokenJWT.refreshToken });
                    }
                } else {
                    // Token non ancora letto: si richiede al server (con cookie authentication)
                    let _url = $AT_Urls.ApiUrlWebApp;
                    if (accesskey) {
                        _url = _url + 'auth/guest-token/' + accesskey;
                    } else if (id) {
                        _url = _url + 'auth/cross-auth-token/' + id.toString();
                    } else {
                        _url = _url + 'auth/token';
                    }
                    $.ajax({
                        type: 'GET',
                        url: _url,
                        contentType: 'application/json; charset=utf-8',
                        dataType: 'json',
                    }).done(function (r) {
                        var _tokenJWT = _setToken(r.Token, r.Expire, r.RefreshToken)
                        var _expiresIn = Date.parse(_tokenJWT.expiresIn);
                        if (refreshIfExiperd && ((_expiresIn - Date.now()) <= 0)) {
                            // token scaduto: si chiede il refresh
                            AuthJWT.RefreshTokenAsync().then((token) => {
                                resolve(token);
                            }).catch((jqXHR, textStatus, errorThrown) => {
                                reject(jqXHR, textStatus, errorThrown);
                            });
                        } else {
                            resolve(r);
                        }
                    }).fail(function (jqXHR, textStatus, errorThrown) {
                        reject(jqXHR, textStatus, errorThrown);
                    });
                }
            })
        },

        GetToken: (refreshIfExiperd, accesskey, id) => {
            var _tokenJWT = _getToken();
            if (_tokenJWT.accessToken) {
                // Token già letto in precedenza...
                var _expiresIn = Date.parse(_tokenJWT.expiresIn);
                if (refreshIfExiperd && ((_expiresIn - Date.now()) <= 0)) {
                    // se token scaduto si chiede il refresh
                    return AuthJWT.RefreshToken()
                } else {
                    return { Token: _tokenJWT.accessToken, Expire: _tokenJWT.expiresIn, RefreshToken: _tokenJWT.refreshToken };
                }
            } else {
                // Token non ancora letto: si richiede al server (con cookie authentication)
                let _url = $AT_Urls.ApiUrlWebApp;
                if (accesskey) {
                    _url = _url + 'auth/guest-token/' + accesskey;
                } else if (id) {
                    _url = _url + 'auth/cross-auth-token/' + id.toString();
                } else {
                    _url = _url + 'auth/token';
                }
                $.ajax({
                    type: 'GET',
                    url: _url,
                    async: false,
                    contentType: 'application/json; charset=utf-8',
                    dataType: 'json',
                }).done(function (r) {
                    _tokenJWT = _setToken(r.Token, r.Expire, r.RefreshToken)
                }.bind(this)).fail(function (jqXHR, textStatus, errorThrown) {
                    return null;
                });
                if (_tokenJWT.accessToken) {
                    // Token già letto in precedenza...
                    var _expiresIn = Date.parse(_tokenJWT.expiresIn);
                    if (refreshIfExiperd && ((_expiresIn - Date.now()) <= 0)) {
                        // se token scaduto si chiede il refresh
                        return AuthJWT.RefreshToken()
                    } else {
                        return { Token: _tokenJWT.accessToken, Expire: _tokenJWT.expiresIn, RefreshToken: _tokenJWT.refreshToken };
                    }
                }
            }
        },

        RefreshTokenAsync: () => {
            return new Promise((resolve, reject) => {
                var _tokenJWT = _getToken();
                var param = {
                    Token: _tokenJWT.accessToken,
                    RefreshToken: _tokenJWT.refreshToken
                };
                $.ajax({
                    type: 'POST',
                    url: $AT_Urls.ApiUrlWebApp + 'auth/refresh',
                    contentType: 'application/json; charset=utf-8',
                    dataType: 'json',
                    data: JSON.stringify(param)
                }).done(function (r) {
                    var _tokenJWT = _setToken(r.Token, r.Expire, r.RefreshToken)
                    resolve(r);
                }.bind(this)).fail(function (jqXHR, textStatus, errorThrown) {
                    reject(jqXHR, textStatus, errorThrown);
                });

            })
        },

        RefreshToken: () => {
            var _tokenJWT = _getToken();
            var param = {
                Token: _tokenJWT.accessToken,
                RefreshToken: _tokenJWT.refreshToken
            };
            $.ajax({
                type: 'POST',
                async: false,
                url: $AT_Urls.ApiUrlWebApp + 'auth/refresh',
                contentType: 'application/json; charset=utf-8',
                dataType: 'json',
                data: JSON.stringify(param)
            }).done(function (r) {
                var _tokenJWT = _setToken(r.Token, r.Expire, r.RefreshToken)
                return r;
            }.bind(this)).fail(function (jqXHR, textStatus, errorThrown) {
                return null;
            });
        }

    }

}(window.jQuery, window.AT_Urls, window));