using System.Text;
using Inlinea.AssoAste.Backend.Features.Email;

namespace Inlinea.AssoAste.Backend.Tests.Email;

public sealed class EmailTrasportoTests : IDisposable
{
    readonly string _cartella = Path.Combine(Path.GetTempPath(), "assoaste-eml-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_cartella)) Directory.Delete(_cartella, true); }

    static MessaggioEmail Messaggio() => new(
        new EmailComposta("noreply@assoaste.it", "Mario Rossi", "mario@example.com", ["a@x.it"], [], ["ccn@x.it"],
            "Oggetto di prova", "<p>Ciao</p>", "Ciao"),
        [new AllegatoGenerato("scheda.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", Encoding.UTF8.GetBytes("x"))]);

    [Fact]
    public void CreaMime_CampiEAllegati()
    {
        var m = EmailTrasporto.CreaMime(Messaggio());
        var da = Assert.Single(m.From.Mailboxes);
        Assert.Equal("noreply@assoaste.it", da.Address);
        Assert.Equal("Mario Rossi", da.Name);
        Assert.Equal("mario@example.com", Assert.Single(m.ReplyTo.Mailboxes).Address);
        Assert.Equal("ccn@x.it", Assert.Single(m.Bcc.Mailboxes).Address);
        Assert.Equal("Oggetto di prova", m.Subject);
        Assert.Equal("scheda.docx", Assert.Single(m.Attachments).ContentDisposition.FileName);
        Assert.Contains("<p>Ciao</p>", m.HtmlBody);
        Assert.Equal("Ciao", m.TextBody.Trim());
    }

    [Fact]
    public async Task Pickup_ScriveUnFileEml()
    {
        await new PickupEmailTrasporto(_cartella).Invia(Messaggio(), CancellationToken.None);
        var f = Assert.Single(Directory.GetFiles(_cartella, "*.eml"));
        Assert.Contains("Oggetto di prova", await File.ReadAllTextAsync(f));
    }
}
