#nullable disable
// Copiato dal sito legacy (Models/AcquistaButtonModel.cs): System.Web.Mvc -> Microsoft.AspNetCore.Mvc.Rendering.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Inlinea.AssoAste.Models
{
    public class AcquistaButtonModel
    {
        public string ControllerName { get; set; }
        public string ActionName { get; set; }
        public List<Product> Products { get; set; }
        public string Ruolo { get; set; }
        public string AuctionId { get; set; }
    }
}