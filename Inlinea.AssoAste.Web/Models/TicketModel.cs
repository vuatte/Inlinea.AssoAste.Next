#nullable disable
// Copiato dal sito legacy (Models/TicketModel.cs): System.Web.Mvc -> Microsoft.AspNetCore.Mvc.Rendering.
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Inlinea.AssoAste.Models
{
    public class TicketModel: IForm
    {
        public string controllerName { get; set; }
        public string actionName { get; set; }

        public Procedura Procedura { get; set; }

        public List<Product> Products { get; set; }

        [Required(ErrorMessage = "Il nome è obbligatorio")]
        [Display(Name = "Nome")]
        public string Nome { get; set; }

        [Required(ErrorMessage = "Il cognome è obbligatorio")]
        [Display(Name = "Cognome")]
        public string Cognome { get; set; }

        [Required(ErrorMessage = "L'email è obbligatoria")]
        [EmailAddress(ErrorMessage = "Inserisci un indirizzo email valido")]
        [Display(Name = "Email")]
        public string Email { get; set; }

        [EmailAddress(ErrorMessage = "Inserisci un indirizzo PEC valido")]
        [Display(Name = "PEC")]
        public string PEC { get; set; }

        [Display(Name = "TipologiaOfferente")]
        public string TipologiaOfferente { get; set; }

        [Display(Name = "Codice Fiscale")]
        public string CF { get; set; }

        [Display(Name = "Codice SDI")]
        public string CodiceSdi { get; set; }

        [Display(Name = "Partita IVA")]
        public string PI { get; set; }

        /// <summary>
        /// Tipo di cliente selezionato nel form: "privato" oppure "azienda".
        /// Determina quali campi di fatturazione (CF, oppure RagioneSociale+PI) sono obbligatori.
        /// </summary>
        [Display(Name = "Tipo cliente")]
        public string TipoCliente { get; set; } = "privato";

        [Display(Name = "Ragione sociale")]
        public string RagioneSociale { get; set; }

        [Required(ErrorMessage = "Devi inserire un indirizzo")]
        [Display(Name = "Indirizzo")]
        public string Indirizzo { get; set; }

        [Required(ErrorMessage = "Devi inserire un Comune")]
        [Display(Name = "Comune")]
        public string Comune { get; set; }

        [Required(ErrorMessage = "Devi inserire un CAP")]
        [Display(Name = "Cap")]
        public string Cap { get; set; }

        [Required(ErrorMessage = "Devi inserire la Provincia")]
        [Display(Name = "Provincia")]
        public string Provincia { get; set; }


        [Required(ErrorMessage = "Devi inserire il Cellulare")]
        [Display(Name = "Cellulare")]
        public string Cellulare { get; set; }

        [Display(Name = "TerminiCondizioni")]
        public bool TerminiCondizioni { get; set; }

        [Display(Name = "Privacy")]
        public bool Privacy { get; set; }

        [Display(Name = "PrivacyNewsletter")]
        public bool PrivacyNewsletter { get; set; }

        [Display(Name = "PrivacySocietaGruppo")]
        public bool PrivacySocietaGruppo { get; set; }

        public string Description { get; set; }

        [Required(ErrorMessage = "Devi selezionare il tipo di pagamento")]
        [Display(Name = "Tipo di pagamento")]
        public string VarPagamento { get; set; }

        public string SelectedTribunaleId { get; set; }
        public List<SelectListItem> TribunaliList { get; set; } = new List<SelectListItem>();

        public string SelectedTipoProcedura { get; set; }
        public string NumeroProcedura { get; set; }
        public string AnnoProcedura { get; set; }
        public string NumeroLotto { get; set; }
        public List<SelectListItem> TipoProceduraList { get; set; } = new List<SelectListItem>();

        public bool IsVenditore { get; set; }
    }
}