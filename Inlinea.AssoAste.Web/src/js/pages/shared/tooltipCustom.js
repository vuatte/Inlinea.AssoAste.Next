
function loadCustomTooltip() {
    //array elementi target 
    var targets = $('[rel~=tooltip]');

    //sgancia gli eventi 
    targets.off('mouseenter');
    targets.off('mouseleave');
    //li ridefinisce
    targets.on('mouseenter', function (event) { createToolTip(event.target) });
    targets.on('mouseleave', function (event) { remove_tooltip(event.target) });
}

function createToolTip(item) {
    //crea il div che farà da tooltip
    var target = $(item);
    var title = target.attr('title');

    if (!title || title == '') {
        //html variabile, a volte si usa l' icona legata a un parent a volte un elemento span, anchor d, o altro irettamemte
        target = $(item).parent();
        title = target.attr('title');
    }
    
    if (!title || title == '')
        return false;

    //marca l' elemento originario 
    target.attr("dummy", "true");

    //devo rimuovere il title standard ma devo poi ricordarmelo per il ripristino sul mouseleave
    var tooltip = $('<div id="tooltip" oldtitle="' + title + '"></div>');
    target.removeAttr('title');
    //crea il tooltip 
    tooltip.css('opacity', 1).css('z-index', 20000)
        .html(title)
        .appendTo('body');

    //posizionamento
    init_tooltip(tooltip, target);
}

function remove_tooltip(item) {
    //individua il tooltip e lo rimuove
    var tooltip = $('#tooltip');
    var title = tooltip.attr('oldtitle');
    var target = $('[dummy="true"]');

    tooltip.animate({ top: '-=10', opacity: 0 }, 50, function () {
        $(this).remove();
    });

    //ripristina elemento originale e distrugge il tooltip        
    target.attr('title', title);
    target.removeAttr('dummy');
    tooltip.remove();
}

function init_tooltip(tooltip, target) {
    //prende il div del tooltip e lo posiziona ad hoc
    if ($(window).width() < tooltip.outerWidth() * 1.5)
        tooltip.css('max-width', $(window).width() / 2);
    else
        tooltip.css('max-width', 340);

    var pos_left = target.offset().left + (target.outerWidth() / 2) - (tooltip.outerWidth() / 2),
        pos_top = target.offset().top - tooltip.outerHeight() - 20;

    if (pos_left < 0) {
        pos_left = target.offset().left + target.outerWidth() / 2 - 20;
        tooltip.addClass('left');
    }
    else
        tooltip.removeClass('left');

    if (pos_left + tooltip.outerWidth() > $(window).width()) {
        pos_left = target.offset().left - tooltip.outerWidth() + target.outerWidth() / 2 + 20;
        tooltip.addClass('right');
    }
    else
        tooltip.removeClass('right');

    if (pos_top < 0) {
        var pos_top = target.offset().top + target.outerHeight();
        tooltip.addClass('top');
    }
    else
        tooltip.removeClass('top');

    tooltip.css({ left: pos_left, top: pos_top })
        .animate({ top: '+=10', opacity: 1 }, 50);
}