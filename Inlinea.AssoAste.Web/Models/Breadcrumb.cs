#nullable disable
// Copiato dal sito legacy.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Inlinea.AssoAste.Models
{
    public class BreadcrumbItem
    {
        public string Title { get; set; }
        public string Url { get; set; }

        public BreadcrumbItem(string title, string url)
        {
            Title = title;
            Url = url;
        }
    }
}