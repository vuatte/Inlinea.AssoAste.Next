using System.Security.Cryptography;
using System.Text;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public class DocuSignWebhookTests
{
    const string Chiave = "chiave-hmac-di-test";
    const string Completed = """{"event":"envelope-completed","data":{"envelopeId":"env-1","envelopeSummary":{"recipients":{"signers":[{"declinedReason":null,"tabs":{"formulaTabs":[{"paymentDetails":{"status":"paid"}}]}}]}}}}""";
    const string Declined = """{"event":"envelope-declined","data":{"envelopeId":"env-1","envelopeSummary":{"recipients":{"signers":[{"declinedReason":"Importo errato"}]}}}}""";

    static DefaultHttpContext Contesto(string corpo, string? firma)
    {
        var c = new DefaultHttpContext();
        c.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(corpo));
        if (firma is not null) c.Request.Headers["X-DocuSign-Signature-1"] = firma;
        return c;
    }

    static string Firma(string corpo) => Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Chiave), Encoding.UTF8.GetBytes(corpo)));

    static async Task<int> Esegui(string corpo, string? firma)
    {
        var db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        // Busta non nota: il servizio non viene mai usato.
        var r = await DocuSignWebhook.RiceviAsync(Contesto(corpo, firma).Request, db, null!,
            Options.Create(new DocuSignOptions { HmacKey = Chiave }), NullLogger<ContrattoService>.Instance, default);
        return ((IStatusCodeHttpResult)r).StatusCode!.Value;
    }

    [Fact]
    public async Task SenzaFirmaValida_401()
    {
        Assert.Equal(401, await Esegui(Completed, null));
        Assert.Equal(401, await Esegui(Completed, Firma("altro")));
    }

    [Fact]
    public async Task Corpo_OltreLimite_413()
    {
        var corpo = new string('x', 256 * 1024 + 1);
        Assert.Equal(413, await Esegui(corpo, Firma(corpo)));
    }

    [Fact] public async Task BustaSconosciuta_Rifiutata_200_NessunEffetto() => Assert.Equal(200, await Esegui(Declined, Firma(Declined)));

    [Fact]
    public async Task PayloadNonRiconosciuto_200()
    {
        const string x = "non json";
        Assert.Equal(200, await Esegui(x, Firma(x)));
    }

    [Fact]
    public void Leggi_Completed_EstraeEnvelopeEStatoPagamento() =>
        Assert.Equal(new EventoBusta("envelope-completed", "env-1", null, "paid"), DocuSignWebhook.Leggi(Encoding.UTF8.GetBytes(Completed)));

    [Fact]
    public void Leggi_Declined_EstraeMotivo() =>
        Assert.Equal("Importo errato", DocuSignWebhook.Leggi(Encoding.UTF8.GetBytes(Declined))!.MotivoRifiuto);

    [Fact]
    public void Leggi_Malformato_Null()
    {
        Assert.Null(DocuSignWebhook.Leggi("{"u8));
        Assert.Null(DocuSignWebhook.Leggi("""{"event":"x"}"""u8));
    }
}
