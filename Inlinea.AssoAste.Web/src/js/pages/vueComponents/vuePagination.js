'use strict';

Vue.component('vue-pagination', {
    props: {
        totalPages: [Number, String],
        currentPage: [Number, String]
    },
    template: ` 
    <ul v-if="totalPages">
        <li :class="{disabled : currentPage === 1}" :key="'decrement'">
            <a @click="emitChange(currentPage -1, $event)" :class="{disabled : currentPage === 1}"> < </a>
        </li>

        <li :class="{active : currentPage === 1}" :key="'first'">
            <a @click="emitChange(1, $event)"> 1 </a>
        </li>
    
        <li>
            <a class="puntini" v-if="currentPage > 4">...</a>
        </li>

        <li v-for="item in items" :class="{active : currentPage === item}" :key='item' v-show="visibleItems.indexOf(item)>=0">
            <transition name="fade">
                <a @click="emitChange(item, $event)">
                    {{item}}
                    <span v-show="currentPage === item" class="sr-only">
                        (current)
                    </span>
                </a>
            </transition>
        </li>

        <li>
            <a v-if="totalPages - currentPage >= 3 && totalPages != 4 " class="puntini">...</a>
        </li>

        <li :class="{active : currentPage === items[items.length-1]}" v-show="totalPages > 5" :key="'last'">
            <a @click="emitChange(items[items.length-1], $event)">{{totalPages}}</a>
        </li>

        <li :key="'increment'" :class="{disabled : currentPage === items[items.length-1] || totalPages === 1}">
          <a @click="emitChange(currentPage + 1, $event)"
            :class="{disabled : currentPage === items[items.length-1] || totalPages === 1}"> > </a>
        </li>
    </ul>
            `,
    data: function data() {
        return {
            items: []
        };
    },
    methods: {
        emitChange: function emitChange(item, $event) {
            //controllo se l'elemento cliccato non sia disabilitato
            if ($event && $event.target.attributes["class"] && $event.target.attributes["class"].value) {
                return;
            }
            this.$emit('change-page', item, $event);
        }
    },
    mounted: function mounted() {
        this.items = makeArray(this.totalPages - 1, 2);
    },
    computed: {
        visibleItems: function visibleItems() {
            var numberOfItems = 3;
            var currentPage = parseInt(this.currentPage || 1);
            var totalPages = parseInt(this.totalPages || 1);

            //1,2,3,4,5
            if (currentPage <= numberOfItems || totalPages == 4) {
                return makeArray(numberOfItems, 2);
            }

            //6,7,8, total - 3
            if (currentPage <= totalPages - numberOfItems) {
                return makeArray(numberOfItems, currentPage - 1);
            }

            //total -4,3,2,1
            return makeArray(numberOfItems, totalPages - numberOfItems);
        }
    },
    watch: {
        totalPages: function totalPages(val) {
            this.items = makeArray(this.totalPages - 1, 2);
        }
    }
});
/**
 * generate an array of item thanks to the callback fn
 * @param {!Number} count number of  page 
 * @param {?Number} initialValue the initial value of i
 * @returns {any[]} object
 */

function makeArray(count, initialValue) {
    var result = [];
    initialValue = initialValue || 0;
    for (var i = initialValue; i < count + initialValue; i++) {
        result.push(i);
    }
    return result;
}
