/*
 * VueUtils v.2.0
 *
 * Lista di filtri più comuni per Vue
 * 
 * Copyright (C) Astetelematiche
 *
 * (Ricordati di includere questo file DOPO Vue e PRIMA del tuo codice)
 */
if (typeof Vue === 'undefined' || !Vue) throw new Error('Vue non è istanziato, sicuro di aver incluso vueUtils.js dopo quello di vue?');

//serve a aggiungere un validatore alla classe Date
// ReSharper disable once NativeTypePrototypeExtending
Date.prototype.isValid = function () {
    // ReSharper disable once SimilarExpressionsComparison
    return this.getTime() === this.getTime();
};

// ReSharper disable once NativeTypePrototypeExtending
Number.prototype.pad = function (size) {
    var s = String(this);
    while (s.length < (size || 2)) {
        s = '0' + s;
    }
    return s;
};

// ReSharper disable once NativeTypePrototypeExtending
String.prototype.capitalize = function () {
    return this.charAt(0).toUpperCase() + this.slice(1);
};

// ReSharper disable once NativeTypePrototypeExtending
Number.prototype.toMSS = function () {
    return parseInt(this.valueOf() / 60) + ':' + parseInt(this.valueOf() % 60).pad(2);
};

Vue.config.errorHandler = function (err, vm, info) {
    console.error('Vue Error:', info, err);
    // jsException non definita - rimosso per evitare errori
};

Vue.config.warnHandler = function (msg, vm, trace) {
    console.error('Vue Warning:', trace, msg);
    // jsException non definita - rimosso per evitare errori
};

//oggetto per la gestione di tutti i filtri più comuni usati in vue 
//l'oggetto è un array di {name:'nomeFIltro', action:'metodoDelFiltro()'}
var filter = [
    {
        name: 'euro',
        action: function (value) {
            if (!value) return '';
            return '€ ' + Number(value).toLocaleString('it-IT', { minimumFractionDigits: 2 });
        }
    },
    {
        name: 'money',
        action: function (value) {
            //if (!value) return '';
            //return Number(value).toLocaleString('it-IT', { minimumFractionDigits: 2 });
            //if (typeof value === 'number' && !isNaN(value)) return Number(value).toLocaleString('it-IT', { minimumFractionDigits: 2 });
            //const opz = { style: "currency", currency: "EUR" };
            //if (typeof value === 'number' && !isNaN(value)) return Number(value).toLocaleString('it-IT', opz).replace("€", "").replace(" ", "");
            if (typeof value === 'number' && !isNaN(value)) return new Intl.NumberFormat('it-IT', { style: 'decimal', useGrouping: true, minimumFractionDigits: 2 }).format(value);
            return '';
        }
    },
    {
        name: 'date',
        action: function (value, format) {
            if (!value || value == '0001-01-01T00:00:00') return '';
            format = format || 'DD/MM/YYYY HH:mm:ss';
            return moment(value).format(format);
        }
    },
    {
        name: 'dateonly',
        action: function (value, format) {
            if (!value || value == '0001-01-01T00:00:00') return '';
            format = format || 'DD/MM/YYYY';
            return moment(value).format(format);
        }
    },
    {
        name: 'mmss',
        action: function (value) {
            if (!value) return '';
            if (value < 60) return value.toString();
            else if (value % 60 == 0) return parseInt(value / 60);
            else return (value < 0 ? 0 : value).toMSS();
        }
    },
    {
        name: 'mminsec',
        action: function (value) {
            if (!value) return '';
            return value < 60 ? 'secondi' : 'minuti';
            //return value < 60 ? 'secondi' : value == 60 ? 'minuto' : 'minuti';
        }
    },
    {
        name: 'boolean',
        action: function (value) {
            return value ? 'Si' : 'No';
        }
    },
    {
        name: 'humanize',
        action: function (item) {
            if (!item) return '';
            var wordArray = item.split(" ");
            var editedArray = wordArray.map(function (word) {
                return word.capitalize().match(/[A-Z][a-z]+/g).join(' ');
            });
            return editedArray.join(' ');
        }
    },
    {
        name: 'capitalize',
        action: function (value) {
            if (!value) return '';
            value = value.toString();
            return value.charAt(0).toUpperCase() + value.slice(1).toLowerCase();
        }
    },
    {
        name: 'smartTruncate',
        action: function (value, custommax, defaultmin) {            
            var defaultmax = 50;
            defaultmin = defaultmin || 12;
            value = value || '';
            custommax = custommax || defaultmax;
            if (value.length <= custommax)
                return value;
            
            while (value.substring(custommax - 1, custommax) != ' ' && custommax > defaultmin ) {
                custommax--;
            }
            return  value.substring(0, custommax) + "...";             
        }
    },
    {
        name: 'enumName',
        action: function (value, enums) {

            var retval = '';
            for (property in enums)
                if (value === enums[property]) {
                    retval = property;
                    break;
                }
            return retval;
        }
    },
    {
        name: 'enumValue',
        action: function (name, enums) {

            var retval = '';
            for (property in enums)
                if (name === property) {
                    retval = enums[property];
                    break;
                }
            return retval;
        }
    }
];

filter.forEach(function (filtro) {
    Vue.filter(filtro.name, filtro.action);
});

filter.lista = function () {
    return this.map(function (item) {
        return item.name;
    });
};

filter.contiene = function (nome) {
    return this.find(function (item) {
        return item.name.toLowerCase() === nome.toLowerCase();
    });
};

console.log('filtri caricati correttamente'); //se è arrivato fin qua significa che tutto è andato bene

Vue.prototype.isOdd = function (element) {
    return element % 2 === 0;
};

Vue.prototype.openLinkNewTab = function (link) {
    window.open(link, '_blank');
};

console.log('prototype caricati correttamenti'); //se è arrivato fin qua significa che tutto è andato bene

Object.freeze(filter);