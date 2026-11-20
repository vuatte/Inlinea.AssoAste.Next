#nullable disable
// Copiato dal sito legacy (Models/Contatto.cs): stesse proprietà e validazioni del form.
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Inlinea.AssoAste.Helpers;

namespace Inlinea.AssoAste.Models
{
    public class Contatto
    {
        /// <summary>
        /// Tipo di utente
        /// 1 - Professionista
        /// 2 - Gestore di asset immobiliari
        /// 3 - Privato
        /// </summary>
        [Required]
        public string tipoUtente { get; set; }


        /// <summary>
        /// Tipo di utente
        /// 1 - Venditore
        /// 2 - Acquirente
        /// </summary>
        [Required]
        public string ruolo { get; set; }

        /// <summary>
        /// Nome
        /// </summary>
        [Required]
        public string nome { get; set; }

        /// <summary>
        /// Cognome
        /// </summary>
        [Required]
        public string cognome { get; set; }

        /// <summary>
        /// Indirizzo di posta elettronica
        /// </summary>
        [Required]
        public string email { get; set; }

        /// <summary>
        /// Numero di telefono
        /// </summary>
        [Required]
        public string telefono { get; set; }

        /// <summary>
        /// Testo del messaggio
        /// </summary>
        [Required]
        public string messaggio { get; set; }

        /// <summary>
        /// Consenso privacy
        /// </summary>
        [MustBeTrue(ErrorMessage = "È necessario accettare la privacy policy")]
        public bool privacy { get; set; }
    }
}