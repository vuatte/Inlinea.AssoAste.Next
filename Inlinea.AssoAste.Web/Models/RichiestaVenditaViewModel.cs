#nullable disable
// Copiato dal sito legacy (Models/RichiestaVenditaViewModel.cs): System.Web.Mvc -> Microsoft.AspNetCore.Mvc.Rendering.
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Inlinea.AssoAste.Helpers;

namespace Inlinea.AssoAste.Models
{
    public class RichiestaVenditaViewModel: IForm
    {
        public string controllerName { get; set; }
        public string actionName { get; set; }

        [Required(ErrorMessage = "Il nome è obbligatorio.")]
        public string Nome { get; set; }

        [Required(ErrorMessage = "Il cognome è obbligatorio.")]
        public string Cognome { get; set; }

        [Required(ErrorMessage = "L'email è obbligatoria.")]
        [EmailAddress(ErrorMessage = "Inserisci un indirizzo email valido.")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Il telefono è obbligatorio.")]
        public string Telefono { get; set; }

        [Required(ErrorMessage = "Il tribunale è obbligatorio.")]
        public string SelectedTribunaleId { get; set; }
        public List<SelectListItem> TribunaliList { get; set; } = new List<SelectListItem>();

        public string NumeroProcedura { get; set; }

        public int? Anno { get; set; }

        public string SelectedTipoProcedura { get; set; }
        public List<SelectListItem> TipoProceduraList { get; set; } = new List<SelectListItem>();

        public string Note { get; set; }

        public bool BeniMobili { get; set; }
        public bool BeniImmobili { get; set; }

        [MustBeTrue(ErrorMessage = "È necessario accettare la privacy policy")]
        public bool AccettoPrivacy { get; set; }
    }
}
