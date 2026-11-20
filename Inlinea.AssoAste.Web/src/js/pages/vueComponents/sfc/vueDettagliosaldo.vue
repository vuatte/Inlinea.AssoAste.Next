<template>
    <div v-show="ismounted && vocidettaglio">
        <p><strong>Importo da versare come saldo prezzo:</strong></p>
        <table class="table table-striped table-bordered">
            <tr>
                <th>Descrizione</th>
                <th>Valore</th>
                <th>Iva</th>
            </tr>
            <tr v-for="(item,index) in vocidettaglio">
                <td>{{item.Descrizione}}</td>
                <td class="text-right text-nowrap px-1">{{ item.Imponibile | euro }}</td>
                <td class="text-right text-nowrap">{{ item.Iva | euro }}</td>
            </tr>
            <tr>
                <td colspan="3" class="text-right text-nowrap"><strong>Totale <span class="text-nowrap">{{totale | euro}}</span></strong></td>
            </tr>
        </table>
        <p v-show="aggiungipostilla">
            <small>Attenzione: Il conteggio potrebbe non essere comprensivo di tutte le voci di spesa</small>
        </p>
    </div>
</template>

<script>

    module.exports = {
        props: {
            vocidettaglio: { type: Array },
            ismounted: { type: Boolean },
            aggiungipostilla: { type: Boolean }
        },
        data: function () {
            return {
            }
        },
        computed: {
            totale: function () {
                //debugger
                initialValue = 0;
                sumWithInitial = 0;
                if (this.ismounted && this.vocidettaglio) {
                    sumWithInitial = this.vocidettaglio.reduce(
                        (accumulator, currentValue) => accumulator + (currentValue.Imponibile + currentValue.Iva), initialValue
                    );
                }
                return sumWithInitial;
            }
        },
        mounted: function () {
            //debugger
        },
        methods: {

        }
    }

</script>
