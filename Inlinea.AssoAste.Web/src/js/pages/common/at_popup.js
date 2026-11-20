// Necessita di "_AT_popup.cshtml", che contiene il codice html delle modali

(function (global, factory) {

    if (typeof (jQuery) !== "function") {
        throw "'JQuery' undefined"
    }

    global.at_popup = factory();

}(window, function () {

    var at_popup_callback = {
        ok: null,
        no: null,
        paramobj: null
    }

    var at_popup_modal_confirm = null;
    if ($.fn.modal) {
        at_popup_modal_confirm = $('#at_modal_confirm').modal({
            backdrop: 'static',
            keyboard: false,
            focus: true,
            show: false
        });
    }

    var at_popup_modal_confirm_nostatic = null;
    if ($.fn.modal) {
        at_popup_modal_confirm_nostatic = $('#at_modal_confirm_nostatic').modal({
            backdrop: false,
            keyboard: false,
            focus: true,
            show: false
        });
    }

    var at_popup_modal_message = null;
    if ($.fn.modal) {
        at_popup_modal_message = $('#at_modal_message').modal({
            backdrop: 'static',
            keyboard: false,
            focus: true,
            show: false
        });
    }

    var at_popup_modal_message_nostatic = null;
    if ($.fn.modal) {
        at_popup_modal_message_nostatic = $('#at_modal_message_nostatic').modal({
            backdrop: false,
            keyboard: false,
            focus: true,
            show: false
        });
    }

    var at_modal_success = null;
    if ($.fn.modal) {
        at_modal_success = $('#at_modal_success').modal({
            backdrop: 'static',
            keyboard: false,
            focus: true,
            show: false
        });
    }

    var at_modal_error = null;
    if ($.fn.modal) {
        at_modal_error = $('#at_modal_error').modal({
            backdrop: 'static',
            keyboard: false,
            focus: true,
            show: false
        });
    }

    var at_modal_connection_error = null;
    if ($.fn.modal) {
        at_modal_connection_error = $('#at_modal_noconnection').modal({
            backdrop: 'static',
            keyboard: false,
            focus: true,
            show: false
        });
    }

    setTimeout(function () {
        $("#at_modal_confirm_yes").on("click", function () {
            if (typeof (at_popup_callback.ok) === 'function') {
                at_popup_callback.ok(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_confirm_no").on("click", function () {
            if (typeof (at_popup_callback.no) === 'function') {
                at_popup_callback.no(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_confirm_nostatic_yes").on("click", function () {
            if (typeof (at_popup_callback.ok) === 'function') {
                at_popup_callback.ok(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_confirm_nostatic_no").on("click", function () {
            if (typeof (at_popup_callback.no) === 'function') {
                at_popup_callback.no(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_message_ok").on("click", function () {
            if (typeof (at_popup_callback.ok) === 'function') {
                at_popup_callback.ok(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_message_nostatic_ok").on("click", function () {
            if (typeof (at_popup_callback.ok) === 'function') {
                at_popup_callback.ok(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_success_yes").on("click", function () {
            if (typeof (at_popup_callback.ok) === 'function') {
                at_popup_callback.ok(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_error_yes").on("click", function () {
            if (typeof (at_popup_callback.ok) === 'function') {
                at_popup_callback.ok(at_popup_callback.paramobj);
            }
        });
        $("#at_modal_noconnection_yes").on("click", function () {
            if (typeof (at_popup_callback.ok) === 'function') {
                at_popup_callback.ok(at_popup_callback.paramobj);
            }
        });

    }, 500);

    return {
        confirm: (title, msg, callbackOk, callbackNok, paramobj) => {
            if (at_popup_modal_confirm) {
                $('#at_modal_confirm_title').html(title);
                $('#at_modal_confirm_msg').html(msg);
                at_popup_modal_confirm.modal("show");
                at_popup_callback.ok = callbackOk;
                at_popup_callback.no = callbackNok;
                at_popup_callback.paramobj = paramobj;
            }
        },
        confirm_nostatic: (title, msg, callbackOk, callbackNok, paramobj) => {
            if (at_popup_modal_confirm_nostatic) {
                $('#at_modal_confirm_nostatic_title').html(title);
                $('#at_modal_confirm_nostatic_msg').html(msg);
                at_popup_modal_confirm_nostatic.modal("show");
                at_popup_callback.ok = callbackOk;
                at_popup_callback.no = callbackNok;
                at_popup_callback.paramobj = paramobj;
            }
        },
        message: (title, msg, callbackOk, paramobj) => {
            if (at_popup_modal_message) {
                $('#at_modal_message_title').html(title);
                $('#at_modal_message_msg').html(msg);
                at_popup_modal_message.modal("show");
                at_popup_callback.ok = callbackOk;
                at_popup_callback.paramobj = paramobj;
            }
        },
        message_nostatic: (title, msg, callbackOk, paramobj) => {
            if (at_popup_modal_message_nostatic) {
                $('#at_modal_message_nostatic_title').html(title);
                $('#at_modal_message_nostatic_msg').html(msg);
                at_popup_modal_message_nostatic.modal("show");
                at_popup_callback.ok = callbackOk;
                at_popup_callback.paramobj = paramobj;
            }
        },
        error: (msg, guid, callbackOk, paramobj) => {
            if (typeof at_wait_message_stop == 'function') {
                at_wait_message_stop();
            }
            if (window.AT_Exception.ShowDetails) {
                $('#at_modal_error_standard').hide();
                $('#at_modal_error_msg').html(msg);
            } else {
                $('#at_modal_error_standard').show();
                $('#at_modal_error_msg').html('');
            }
            if (window.AT_Exception.ShowGuid && guid) {
                $('#at_modal_error_guid').html('(codice da comunicare: ' + guid + ')<br/>');
            } else {
                $('#at_modal_error_guid').html('');
            }
            if (at_modal_error) {
                at_modal_error.modal("show");
            }
            at_popup_callback.ok = callbackOk;
            at_popup_callback.paramobj = paramobj;
        },
        success: (msg, callbackOk, paramobj) => {
            if (at_modal_success) {
                $('#at_modal_success_msg').html(msg);
                at_modal_success.modal("show");
                at_popup_callback.ok = callbackOk;
                at_popup_callback.paramobj = paramobj;
            }
        },
        connection_error: (callbackOk, paramobj) => {
            if (typeof at_wait_message_stop == 'function') {
                at_wait_message_stop();
            }
            at_popup_callback.ok = callbackOk;
            at_popup_callback.paramobj = paramobj;
            if (at_modal_connection_error && !at_modal_connection_error.hasClass('in')) {
                at_modal_connection_error.modal("show");
            }
        }
    };

}));