#nullable disable
// Copiato dal sito legacy (Helpers/MustBeTrueAttribute.cs).
using System.ComponentModel.DataAnnotations;

namespace Inlinea.AssoAste.Helpers
{
    public class MustBeTrueAttribute : ValidationAttribute
    {
        public override bool IsValid(object value)
        {
            return value is bool b && b;
        }
    }
}
