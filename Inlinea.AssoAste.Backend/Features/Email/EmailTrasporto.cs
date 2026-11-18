using MailKit.Security;
using MimeKit;

namespace Inlinea.AssoAste.Backend.Features.Email;

public record MessaggioEmail(EmailComposta Email, IReadOnlyList<AllegatoGenerato> Allegati);

public interface IEmailTrasporto
{
    Task Invia(MessaggioEmail m, CancellationToken ct);
}

public static class EmailTrasporto
{
    public static MimeMessage CreaMime(MessaggioEmail m)
    {
        var e = m.Email;
        var msg = new MimeMessage { Subject = e.Oggetto };
        msg.From.Add(new MailboxAddress(e.MittenteNome ?? "", e.MittenteIndirizzo));
        if (e.RispondiA is { } r) msg.ReplyTo.Add(MailboxAddress.Parse(r));
        msg.To.AddRange(e.A.Select(MailboxAddress.Parse));
        msg.Cc.AddRange(e.Cc.Select(MailboxAddress.Parse));
        msg.Bcc.AddRange(e.Ccn.Select(MailboxAddress.Parse));
        var body = new BodyBuilder { HtmlBody = e.Html, TextBody = e.Testo };
        foreach (var a in m.Allegati) body.Attachments.Add(a.NomeFile, a.Contenuto, ContentType.Parse(a.Mime));
        msg.Body = body.ToMessageBody();
        return msg;
    }

    /// <summary>Pickup se CartellaPickup è impostata, altrimenti SMTP; senza nessuna delle due l'avvio fallisce.</summary>
    public static IEmailTrasporto Crea(SmtpOptions o) =>
        !string.IsNullOrWhiteSpace(o.CartellaPickup) ? new PickupEmailTrasporto(o.CartellaPickup)
        : !string.IsNullOrWhiteSpace(o.Host) ? new SmtpEmailTrasporto(o)
        : throw new InvalidOperationException("Configurare Email:Smtp:CartellaPickup (sviluppo) o Email:Smtp:Host (produzione).");
}

public class PickupEmailTrasporto(string cartella) : IEmailTrasporto
{
    public async Task Invia(MessaggioEmail m, CancellationToken ct)
    {
        Directory.CreateDirectory(cartella);
        var file = Path.Combine(cartella, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");
        await EmailTrasporto.CreaMime(m).WriteToAsync(file, ct);
    }
}

public class SmtpEmailTrasporto(SmtpOptions o) : IEmailTrasporto
{
    public async Task Invia(MessaggioEmail m, CancellationToken ct)
    {
        using var smtp = new MailKit.Net.Smtp.SmtpClient();
        var sicurezza = Enum.TryParse<SecureSocketOptions>(o.Sicurezza == "Nessuna" ? "None" : o.Sicurezza, true, out var s) ? s : SecureSocketOptions.Auto;
        await smtp.ConnectAsync(o.Host!, o.Porta, sicurezza, ct); // Host garantito da EmailTrasporto.Crea
        if (!string.IsNullOrEmpty(o.Utente)) await smtp.AuthenticateAsync(o.Utente, o.Password ?? "", ct);
        await smtp.SendAsync(FormatOptions.Default, new MailKit.SendRequest(EmailTrasporto.CreaMime(m)), ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
