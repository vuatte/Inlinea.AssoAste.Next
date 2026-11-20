/**
 * FILE DI SCRIPT JS COMUNI A TUTTA L'APPLICAZIONE
 */

/**
 * Inizializzazione
 */
(function (init) {

    init(window.jQuery, window, document);

}(function ($, window, document) {

    $(function () {

        //imposto il locale di moment in italiano
        //moment.locale('it');

    });

}));


function formatDecimal(value, decPlaces, culture) {
    culture = culture || 'it-IT';
    decPlaces = parseInt(decPlaces) || 2;
    value = value || 0;
    return new Intl.NumberFormat(culture, { style: 'decimal', useGrouping: true, minimumFractionDigits: decPlaces }).format(value);
}

/**
 * Formatta un numero secondo i parametri impostati
 * @param {number} number Numero da formattare
 * @param {number} decPlaces Numero di cifre decimali
 * @param {char} decSep Separatore decimale
 * @param {char} thouSep Separatore migliaia
 * @returns {string} Numero formattato
 * occhio su valori superiori al milione non funge
 */
function formatMoney(number, decPlaces, decSep, thouSep) {
    decPlaces = isNaN(decPlaces = Math.abs(decPlaces)) ? 2 : decPlaces,
        decSep = typeof decSep === "undefined" ? "." : decSep;
    thouSep = typeof thouSep === "undefined" ? "," : thouSep;
    var sign = number < 0 ? "-" : "";
    var i = String(parseInt(number = Math.abs(Number(number) || 0).toFixed(decPlaces)));
    var j = (j = i.length) > 3 ? j % 3 : 0;

    return sign +
        (j ? i.substr(0, j) + thouSep : "") +
        i.substr(j).replace(/(\decSep{3})(?=\decSep)/g, "$1" + thouSep) +
        (decPlaces ? decSep + Math.abs(number - i).toFixed(decPlaces).slice(2) : "");
}

/*
 * serve per impostare il valore del type all'input (selector) e al bottone
 * 
 * @param {string}       id del campo type password
 * @param {Object<any>}  currentElement elemento html dove impostare la classe
 * 
 * onclick="toggleType('txtPassword', 'pwdusr')"
 */
var toggleType = function (selector, currentElement) {

    var element = document.getElementById(selector);
    if (!element) return console.log("selector inesistente");
    var isPassword = element.type === 'password';
    element.type = isPassword ? 'text' : 'password';
    $(currentElement).toggleClass('shown');
    console.log("toggleType");
    return true;
};

/**
 * Valida il valore contenuto in currentPassword e imposta il msg nel selector
 * 
 * @param {string}    selector          id dell'elemento dove impostare l'eventuale msg
 * @param {string}    currentPassword   id dell'elemento con la password
 * @param {boolean}   validateOnlyEmpty indica se deve validare solo se se la pwd è vuota o no
 * @returns {boolean} Esito del controllo
 */
function validatePwd(selector, currentPassword, validateOnlyEmpty) {

    console.log("validatePwd");

    try {
        var element = document.getElementById(selector);
        var current = document.getElementById(currentPassword);

        var pwd = current.value.replace(/\s/g, '');

        element.innerText = "";
        if (pwd === '') {
            element.innerText = "Campo obbligatorio";
        }
        else {
            if (!validateOnlyEmpty)
                //if (!pwd.match(/^(?=.*[a-z])(?=.*[A-Z])(?=.*?[0-9])(?=.*\d)[a-zA-Z\d]{8,12}$/))
                if (!pwd.match(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)[A-Za-z\d\S]{8,12}$/))
                    //if (!pwd.match(RegExValidatePassword))
                    element.innerText = "Password non valida";
            /*
            •	Almeno 8 caratteri
            •	Almeno 1 numero
            •	Almeno 1 carattere maiuscolo
            •	Almeno 1 carattere minuscolo
            •	Almeno 1 carattere speciale
            if (!pwd.match(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[\W_]).{8,}$/)) {
                element.innerText = "Password non valida";
            */
        }
        if (element.innerText.length === 0)
            $('#' + selector).hide();
        else
            $('#' + selector).show();
    } catch (error) {
        console.error(error);
    }

    return (element.innerText.length === 0);
};

/**
 * Valida il valore contenuto in currentPassword e imposta il msg nel selector
 * 
 * @param {string}    selector          id dell'elemento dove impostare l'eventuale msg
 * @param {string}    currentPassword   id dell'elemento con la password
 * @param {boolean}   validateOnlyEmpty indica se deve validare solo se se la pwd è vuota o no
 * @returns {boolean} Esito del controllo
 */
function validatePwdRV(selector, currentPassword, validateOnlyEmpty) {

    console.log("validatePwdRV");

    try {
        var element = document.getElementById(selector);
        var current = document.getElementById(currentPassword);

        var pwd = current.value.replace(/\s/g, '');

        element.innerText = "";
        if (pwd === '') {
            element.innerText = "Campo obbligatorio";
        }
        else {
            if (!validateOnlyEmpty)
                /*
                 •	Almeno 8 caratteri (come su AG)
                 */
                if (!pwd.match(/.{8,}/))
                    element.innerText = "Password non valida";
        }
        if (element.innerText.length === 0)
            $('#' + selector).hide();
        else
            $('#' + selector).show();
    } catch (error) {
        console.error(error);
    }

    return (element.innerText.length === 0);
};

/**
 *  Valida il valore contenuto in confirmPassword e imposta il msg nel selector
 *  
 * @param {string}    selector          id dell'elemento dove impostare l'eventuale msg
 * @param {string}    confirmPassword   id dell'elemento con la confirm password
 * @param {string}    currentPassword   id dell'elemento con la password
 * @returns {boolean} Esito del controllo
 */
function validateCfrPwd(selector, confirmPassword, currentPassword) {

    console.log("validateCfrPwd");

    try {

        var element = document.getElementById(selector);
        var current = document.getElementById(confirmPassword);
        var other = document.getElementById(currentPassword);

        var pwd = current.value.replace(/\s/g, '');

        element.innerText = "";
        //var mydiv = document.getElementById(selector);
        //element.append("");
        //var error = false;
        if (pwd === '') {
            console.log("Campo obbligatorio");
            element.innerText = "Campo obbligatorio";
            //var mydiv = document.getElementById(selector);
            //mydiv.appendChild(document.createTextNode("Campo obbligatorio"));
            //with .insertAdjacentHTML, preserves event listeners
            //document.getElementById(selector).insertAdjacentHTML('beforeend', "Campo obbligatorio");
            //$("#" + selector).prepend("Campo obbligatorio");
            //element.append("Campo obbligatorio");
            //error = true;
        }
        else {
            if (current.value !== other.value) {
                console.log("Le password non coincidono");
                element.innerText = "Le password non coincidono";
                //var mydiv = document.getElementById(selector);
                //mydiv.appendChild(document.createTextNode("Le password non coincidono"));
                //document.getElementById(selector).insertAdjacentHTML('beforeend', "Le password non coincidono");
                //$("#" + selector).prepend("Le password non coincidono");
                //element.append("Le password non coincidono");
            }
        }

        if (element.innerText.length === 0)
            $('#' + selector).hide();
        else
            $('#' + selector).show();

    } catch (error) {
        console.error(error);
    }

    return (element.innerText.length === 0);
};




/**
 * messaggio + gif loader di attesa
 * @param {string} msg messaggio da inserire nel popup
 */
function at_wait_message(msg) {
    $('body').append($(get_div_load(msg)));
}

/**
* rimuove messaggio e loader di attesa
*/
function at_wait_message_stop() {
    $('#overlay_load').remove();
    $('#snake_load').remove();
}

/**
 * Crea div di sfondo scuro semi-trasparente e gif di loading
 * @param {any} wait_msg    Messaggio
 * @returns {string}        Contenuto HTML
 */
function get_div_load(wait_msg) {
    return '<div id="overlay_load" class="at-wait-overlay"></div>' +
        '<div id="snake_load" role="alert" class="at-wait-content">' +
        '<span style="text-align: center; font-size: 32px; color: white">' +
        '<img alt="" src="/images/loader/snake-loader-white.gif"/></br>' + wait_msg +
        '</span></div>';
}

/*
 * Controllo immissione solo numeri interi
 */
function campoIntKeyPress(id, evt) {
    var ctl = document.getElementById(id);
    if (!ctl) return false;
    var fieldText = ctl.value;
    var charCode = (evt.which) ? evt.which : event.keyCode;
    if (charCode >= 48 && charCode <= 57)
        return true;
    return false;
};


/**
 * serve per essere bindato sul keydown di un textbox
 * @param {!event} e evento del keydown
 * @return {boolean} esito
 */
keyCodeIsNumber = function (e) {

    let ASCIICode = (e.which) ? e.which : e.keyCode;
    //numeric pad
    if (ASCIICode >= 96 && ASCIICode <= 105)
        return true;
    //numeric char 
    else if (ASCIICode >= 48 && ASCIICode <= 57)
        return true;
    //special char
    else if (ASCIICode == 8 || ASCIICode == 46 || ASCIICode == 32 || ASCIICode == 9)
        return true

    return false;
};

/**
 * serve per essere bindato sul keydown di un textbox
 * @param {!event} e evento del keydown
 * @return {boolean} esito
 */
keyCodeIsNumberOrCtrlC = function (e) {

    let ASCIICode = (e.which) ? e.which : e.keyCode;
    //numeric pad
    if (ASCIICode >= 96 && ASCIICode <= 105)
        return true;
    //numeric char 
    else if (ASCIICode >= 48 && ASCIICode <= 57)
        return true;
    //special char
    else if (ASCIICode == 8 || ASCIICode == 46 || ASCIICode == 32 || ASCIICode == 9 || (ASCIICode == 86 && e.ctrlKey && e.key == 'v'))
        return true

    return false;
};


/*
 * Controllo immissione solo numeri decimali (separatore decimale ,)
 */
function campoFloatKeyPress(id, evt) {
    var ctl = document.getElementById(id);
    if (!ctl) return false;
    var fieldText = ctl.value;
    var charCode = (evt.which) ? evt.which : event.keyCode;
    if (charCode >= 48 && charCode <= 57 || charCode == 44)
        if (charCode == 44)
            if (!fieldText.match(/[,]{1}/))
                return true;
            else
                return false;
        else
            return true;
    return false;
};

/*
 * Controllo immissione data (separatore /)
 */
function campoDateKeyPress(id, evt) {
    var ctl = document.getElementById(id);
    if (!ctl) return false;
    var fieldText = ctl.value;
    var charCode = (evt.which) ? evt.which : event.keyCode;
    if (charCode >= 48 && charCode <= 57 || charCode == 47)
        return true;
    return false;
};

/*
 * Controllo immissione orario (separatore :)
 */
function campoTimeKeyPress(id, evt) {
    var ctl = document.getElementById(id);
    if (!ctl) return false;
    var fieldText = ctl.value;
    var charCode = (evt.which) ? evt.which : event.keyCode;
    if (charCode >= 48 && charCode <= 57 || charCode == 58)
        return true;
    return false;
};

/*
 * Determina larghezza area visibile
 */
function getDeviceTypeByScreenSize() {
    const width = window.innerWidth;
    if (width <= 768) {
        return "Mobile";
    } else if (width > 768 && width <= 1024) {
        return "Tablet";
    } else {
        return "Desktop";
    }
}
function IsMobile() {
    return getDeviceTypeByScreenSize() == "Mobile";
}
function IsTablet() {
    return getDeviceTypeByScreenSize() == "Tablet";
}
function IsDesktop() {
    return getDeviceTypeByScreenSize() == "Desktop";
}
function ShowCookieBot(mode) {
    mode == true ? $("#CookiebotWidget").css("display", "") : $("#CookiebotWidget").css("display", "none");
    //provo a ripeterla per la pagina udienza ma NON è la soluzione giusta secondo me
    //va cambiata la struttura js/vue della pagina udienza  AM
    setTimeout(function () {
        mode == true ? $("#CookiebotWidget").css("display", "") : $("#CookiebotWidget").css("display", "none")
    }, 2000);    
}
/**
 * 
 * @param {any} msg         Messaggio
 * @param {any} url         Url
 * @param {any} lineNo      Numero linea
 * @param {any} columnNo    Numero colonna
 * @param {any} error       Messaggio di errore
 */
var jsException = function (msg, url, lineNo, columnNo, error) {

    let _error = msg + "; " + "line :" + lineNo.toString() + "; column: " + columnNo.toString() + "; error: " + error;
    var params = {
        Level: 'error',
        Message: _error,
        Url: url,
        Time: new Date().toISOString(),
        LogInfo: {
            idana: null,
            idv: null,
            pin: null
        }
    }
    ApiCaller.PostAsync({
        api: "logjs/webapp/log",
        params: params,
        authentication: {
            apply: false
        }
    })

    return;
};

window.onerror = function (msg, url, lineNo, columnNo, error) {
    jsException(msg, url, lineNo, columnNo, error);
};




/**
* funzione che va a scrivere su un cookie
* @param {!string} name nome del cookie   
* @param {!string} value valore del cookie da aggiornare
* @param {?number} days giorni da far perdurare
*/
function createCookie(name, value, days) {
    var expires;

    if (days) {
        var date = new Date();
        date.setTime(date.getTime() + (days * 24 * 60 * 60 * 1000));
        expires = "; expires=" + date.toGMTString();
    } else {
        expires = "";
    }

    document.cookie = name + "=" + value + expires + "; path=/; secure";
};

/**
 * funzione che legge un valore di un cookie
 * @param {!string} name nome del valore del cookie
 * @return {string} valore del cookie 
 */
function readCookie(name) {
    try {
        var value = '; ' + document.cookie;
        var parts = value.split('; ' + name + '=');
        if (parts.length === 2) return parts.pop().split(';').shift();

        return '';
    } catch (ex) {
        return '';
    }

};

/**
* funzione che va a rimuovere un cookie
* @param {!string} name nome del cookie   
*/
function removeCookie(name) {
    var expires;
    var date = new Date();
    date.setTime(date.getTime() + (-1 * 60 * 60 * 1000));
    expires = "; expires=" + date.toGMTString();
    document.cookie = name + "=" + expires + "; path=/; secure";
};


/**
* Controlla se una stringa contiene caratteri validi
* @param { any } str Stringa da controllare
* @returns { boolean } Esito del controllo 
*/
function jsEscape(str) {
    if (str)
        return String(str).replace(getInsecureCharRexExp(), function (c) {
            return '\\u' + ('0000' + c.charCodeAt(0).toString(16)).slice(-4);
        });
    else return str;
}

/**
 *  @returns {string} RegEX
 */
function getSecureCharRexExp() {
    return /[\w.&%àéèìòù'",;:\n\x2F\x2D ]/gi;
}

/**
 *  @returns {string} RegEX
 */
function getInsecureCharRexExp() {
    return /[^\w.&%àéèìòù'",;:\n\x2F\x2D ]/gi;
}

/**
 * Valida una stringa
 * @param {any} str Stringa da controllare
 * @returns {boolean} Esito del controllo
 */
function jsEscapeValid(str) {
    if (str === jsEscape(str)) { return true; }
    else { return false; }
}

