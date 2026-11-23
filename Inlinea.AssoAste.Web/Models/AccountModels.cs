using System.ComponentModel.DataAnnotations;
using Inlinea.AssoAste.Helpers;

namespace Inlinea.AssoAste.Models;

// Modelli delle pagine Account. Le regole di sicurezza (password, token, consensi obbligatori) le applica il Backend;
// qui solo i controlli che servono a rimostrare il form con un messaggio chiaro.

public class LoginModel
{
    [Required(ErrorMessage = "Inserisci l'email."), EmailAddress(ErrorMessage = "Email non valida.")] public string? Email { get; set; }
    [Required(ErrorMessage = "Inserisci la password.")] public string? Password { get; set; }
    public string? ReturnUrl { get; set; }
}

public class EmailModel
{
    [Required(ErrorMessage = "Inserisci l'email."), EmailAddress(ErrorMessage = "Email non valida.")] public string? Email { get; set; }
}

public class TokenModel
{
    public string? Token { get; set; }
}

public class ResetPasswordModel
{
    public string? Token { get; set; }
    [Required(ErrorMessage = "Inserisci la nuova password.")] public string? Password { get; set; }
    [Compare(nameof(Password), ErrorMessage = "Le password devono coincidere.")] public string? ConfirmPassword { get; set; }
}

public class RegistrazioneViewModel
{
    [Required(ErrorMessage = "Inserisci il nome."), StringLength(100)] public string? Nome { get; set; }
    [Required(ErrorMessage = "Inserisci il cognome."), StringLength(100)] public string? Cognome { get; set; }
    [Required(ErrorMessage = "Inserisci l'email."), EmailAddress(ErrorMessage = "Email non valida.")] public string? Email { get; set; }
    [StringLength(16, MinimumLength = 11, ErrorMessage = "Il codice fiscale deve essere tra 11 e 16 caratteri.")] public string? CodiceFiscale { get; set; }
    [Required(ErrorMessage = "Inserisci il telefono.")] public string? Telefono { get; set; }
    [Required(ErrorMessage = "Inserisci la password.")] public string? Password { get; set; }
    [Compare(nameof(Password), ErrorMessage = "Le password devono coincidere.")] public string? ConfirmPassword { get; set; }
    [MustBeTrue(ErrorMessage = "Per registrarti devi accettare l'informativa sulla privacy.")] public bool ConsensoPrivacy { get; set; }
    public bool PrivacyNewsletter { get; set; }
    public bool PrivacySocietaGruppo { get; set; }
    [MustBeTrue(ErrorMessage = "Per registrarti devi accettare i termini e le condizioni di servizio.")] public bool ConsensoTermini { get; set; }
}

public class ProfiloViewModel
{
    public string? Email { get; set; } // solo visualizzazione: il cambio email non è previsto
    [Required(ErrorMessage = "Inserisci il nome."), StringLength(100)] public string? Nome { get; set; }
    [Required(ErrorMessage = "Inserisci il cognome."), StringLength(100)] public string? Cognome { get; set; }
    [StringLength(16, MinimumLength = 11, ErrorMessage = "Il codice fiscale deve essere tra 11 e 16 caratteri.")] public string? CodiceFiscale { get; set; }
    public string? Telefono { get; set; }
    [MustBeTrue(ErrorMessage = "Il consenso al trattamento dei dati è obbligatorio.")] public bool Privacy { get; set; }
    public bool PrivacyNewsletter { get; set; }
    public bool PrivacySocietaGruppo { get; set; }
    [MustBeTrue(ErrorMessage = "L'accettazione dei termini e condizioni è obbligatoria.")] public bool ConsensoTermini { get; set; }
}

public class CambioPasswordModel
{
    [Required(ErrorMessage = "Inserisci la password attuale.")] public string? PasswordAttuale { get; set; }
    [Required(ErrorMessage = "Inserisci la nuova password.")] public string? NuovaPassword { get; set; }
    [Compare(nameof(NuovaPassword), ErrorMessage = "Le password devono coincidere.")] public string? ConfermaPassword { get; set; }
}
