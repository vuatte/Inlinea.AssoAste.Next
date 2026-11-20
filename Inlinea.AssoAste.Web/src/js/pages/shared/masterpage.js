$(document).ready(function ($) {
    // tooltip - check if Bootstrap tooltip is available
    if ($.fn.tooltip) {
        $('[data-toggle="tooltip"]').tooltip();
    }
    // preload
    $('#preloader').fadeOut('slow', function () { $(this).remove(); });
    //animazione header 2023 
    window.onscroll = function () {
        scrollFunction()
    };

    function scrollFunction() {
        if (document.body.scrollTop > 150 ||
            document.documentElement.scrollTop > 150) {
            if (document.getElementById("navshrink") != null)
                document.getElementById("navshrink").classList.add("shrink");
        }
        else {
            if (document.getElementById("navshrink") != null)
                document.getElementById("navshrink").classList.remove("shrink");
        }
    }

    //menu di navigazione 2023 che si apre sull'hover anzichè sul click
    $(window).on("load resize", function () {
        if (this.matchMedia("(min-width: 992px)").matches) {
            $(".navbar-nav .dropdown").hover(function () {
                var dropdownMenu = $(this).children(".navbar-nav .dropdown-menu");
                if (dropdownMenu.is(":visible")) {
                    dropdownMenu.parent().toggleClass("open");
                }
            });
        } else {
            //error-->  $dropdown.off("mouseenter mouseleave");
        }
    });

    // bottone back to top
    var btn = $('#button');

    $(window).scroll(function () {
        if ($(window).scrollTop() > 300) {
            btn.addClass('show');
        } else {
            btn.removeClass('show');
        }
    });

    btn.on('click', function (e) {
        e.preventDefault();
        $('html, body').animate({ scrollTop: 0 }, '300');
    });

    // flipbox - commentare se si vuole l'effetto flipbox sull'hover, anzichè sul click
    $(".flip-box").on("click", function (e) {
        $(this).toggleClass('flipped');
    });


    //cookiebot
    let node = document.createElement('script');
    node.src = "https://consent.cookiebot.com/uc.js";
    node.id = "Cookiebot";
    //node.async = true;
    //node.defer = true;
    const dataCbid = document.createAttribute("data-cbid");
    const dataBlockingMode = document.createAttribute("data-blockingmode");
    dataCbid.value = "1e591dfe-62bb-47f2-b0cb-4cb742131752";
    dataBlockingMode.value = "auto";
    node.setAttributeNode(dataCbid);
    node.setAttributeNode(dataBlockingMode);
    document.getElementsByTagName('head')[0].appendChild(node);

    /*<script id="Cookiebot" src="https://consent.cookiebot.com/uc.js" data-cbid="1e591dfe-62bb-47f2-b0cb-4cb742131752" data-blockingmode="auto" type="text/javascript"></script>*/

    setTimeout(loadCustomTooltip, 100);

    //demo alert
    if (
        (document.location.host.toLowerCase() == "demo.astetelematiche.it" || document.location.host.toLowerCase() == "democore.astetelematiche.it") &&
        getDemoCookie() != "ok"
    ) {
        setDemoCookie();
        $("#demoModal").modal();
    }   
});


function getDemoCookie() {
    try {
        var name = 'demo';
        var value = '; ' + document.cookie;
        var parts = value.split('; ' + name + '=');
        if (parts.length === 2) return parts.pop().split(';').shift();

        return '';
    } catch (ex) {
        return '';
    }

}
function setDemoCookie() {
    var expires;    
    var date = new Date();
    date.setTime(date.getTime() + (90 * 60 * 1000));
    expires = "; expires=" + date.toGMTString();
    document.cookie = "demo=ok" + expires + "; path=/; secure";
}