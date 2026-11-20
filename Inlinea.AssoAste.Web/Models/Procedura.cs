#nullable disable
// Copiato dal sito legacy (Models/Procedura.cs): System.Web.Mvc -> Microsoft.AspNetCore.Mvc.Rendering.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Inlinea.AssoAste.Models
{
    public class Procedura
    {
        public string var_role { get; set; }

        public string var_year_procedure { get; set; }

        public string var_auction_id { get; set; }

        public string var_procedure_number { get; set; }

        public string var_lotto { get; set; }

        public Guid? var_procedure_typeid { get; set; }

        public Guid? var_courtid { get; set; }

        public DateTime? var_terminepresentazioneofferte { get; set; }
    }
}