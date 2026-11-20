#nullable disable
// Copiato dal sito legacy.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inlinea.AssoAste.BL.CRM
{
    public enum TipologiaDiOfferente
    {
        [Description("Stato Libero")]
        StatoLibero = 947430000,

        [Description("Coniugato/unito civilmente in regime di separazione legale dei beni")]
        ConiugatoInRegimeDiSeparazioneLegaleDeiBeni = 947430001,

        [Description("Coniugato/unito civilmente in regime di comunione legale dei beni")]
        ConiugatoInRegimeDiComunioneLegaleDeiBeni = 947430002,

        [Description("Minorenne")]
        Minorenne = 947430003,

        [Description("Interdetto,inabilitato o beneficiario di amministrazione di sostegno")]
        InterdettoInabilitatoAmministratoDiSostegno = 947430004,

        [Description("Società o persona giuridica")]
        SocietaOPersonaGiuridica = 947430005,

        [Description("Società Estera")]
        SocietaEstera = 947430010,

        [Description("Offerta formulata da più soggetti")]
        OffertaFormulataDaPiuPersone = 947430006,

        [Description("Cittadino extracomunitario")]
        CittadinoExtracomunitario = 947430007,

        [Description("Associazione Temporanea di Imprese o di scopo (ATI/ATS)")]
        AssociazioneTemporaneaDiImprese = 947430008,

        [Description("Procuratore con procura speciale notarile")]
        ProcuraSpecialeNotarile = 947430009,
    }
}
