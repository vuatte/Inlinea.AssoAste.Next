'use strict';

Vue.component('vue-collapse', {
    props: ['titolo', 'default', 'icon'],
    data: function () {
        return {
            isClose: this.default !== 'open'
        };
    },
    template:
        //        `
        //         <div class ="bordino" :id='camelize(titolo)'>
        //            <span class ="falseexpander">

        //                <a :class ="[isClose ? 'collapsed' : 'expanded', 'expander']" href="#" @click="change">
        //                     <div :id='camelize(titolo + "Title")'>  
        //                     {{titolo}} <i v-if="icon" :class="icon.class" aria-hidden="true" :title="icon.title"></i>
        //                     </div>
        //                </a>

        //                </span>
        //             <transition name="slide-fade">

        //                <div v-show='!isClose'>
        //                    <slot>
        //                    </slot>
        //                </div>

        //             </transition>

        //            </div>
        //`

        "<div class =\"bordino\" :id='camelize(titolo)'>  <span class =\"falseexpander\">                        <a :class =\"[isClose ? 'collapsed' : 'expanded', 'expander']\" href=\"#\" @click=\"change\"><div :id='camelize(titolo + \"Title\")'> {{titolo}} <i v-if=\"icon\" :class=\"icon.class\" aria-hidden=\"true\" :title=\"icon.title\"></i></div>                    </a></span><transition name=\"slide-fade\"><div v-show='!isClose'><slot></slot></div></transition></div>",
    methods: {
        change: function () {
            this.isClose = !this.isClose;
        },
        camelize: function (text) {
            if (!text) return '';
            return text.replace(/(?:^\w|[A-Z]|\b\w|\s+)/g,
                function (match, index) {
                    if (+match === 0) return ""; // or if (/\s+/.test(match)) for white spaces
                    return index === 0 ? match.toLowerCase() : match.toUpperCase();
                });
        }
    },
    mounted: function () {
        if (this.icon) {
            $("#" + this.camelize(this.titolo)).tooltip();
        }
    }
});