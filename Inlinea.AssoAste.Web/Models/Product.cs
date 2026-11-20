#nullable disable
// Copiato dal sito legacy (Models/Product.cs): System.Web.Mvc -> Microsoft.AspNetCore.Mvc.Rendering.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Inlinea.AssoAste.Models
{
    public class Product
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public double Price { get; set; }
        public int? isPreventivo { get; set; }
        public bool IsVenditore { get; set; }
    }
}