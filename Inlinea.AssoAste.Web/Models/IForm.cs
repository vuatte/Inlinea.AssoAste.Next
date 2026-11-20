#nullable disable
// Copiato dal sito legacy (Models/IForm.cs): System.Web.Mvc -> Microsoft.AspNetCore.Mvc.Rendering.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Inlinea.AssoAste.Models
{
    internal interface IForm
    {
        string controllerName { get; set; }

        string actionName { get; set; }
    }
}
