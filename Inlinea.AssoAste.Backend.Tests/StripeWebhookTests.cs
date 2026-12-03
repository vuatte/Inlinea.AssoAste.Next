using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Contratto;
using Inlinea.AssoAste.Backend.Features.Pagamento;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests;

public class StripeWebhookTests
{
    const string Segreto = "whsec_di_test";

    static string Evento(Guid incidentId, string tipo = "checkout.session.completed", string stato = "paid") =>
        $$$$$"""{"id":"evt_1","type":"{{{{{tipo}}}}}","data":{"object":{"id":"cs_1","payment_intent":"pi_1","payment_status":"{{{{{stato}}}}}","amount_total":38200,"metadata":{"incidentId":"{{{{{incidentId}}}}}","ticket":"X"}}}}""";

    static string Firma(string corpo, string segreto = Segreto)
    {
        var t = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var hmac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(segreto), Encoding.UTF8.GetBytes($"{t}.{corpo}"));
        return $"t={t},v1={Convert.ToHexStringLower(hmac)}";
    }

    static async Task<int> Esegui(AmbientePagamento a, string corpo, string? firma, ILogger<ContrattoService>? log = null)
    {
        var c = new DefaultHttpContext();
        c.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(corpo));
        if (firma is not null) c.Request.Headers["Stripe-Signature"] = firma;
        var r = await PagamentoEndpoints.WebhookAsync(c.Request, a.Svc, Options.Create(new StripeOptions { WebhookSecret = Segreto }),
            TimeProvider.System, log ?? NullLogger<ContrattoService>.Instance, default);
        return ((IStatusCodeHttpResult)r).StatusCode!.Value;
    }

    [Fact]
    public async Task FirmaValida_ServizioChiamato_200()
    {
        var a = await AmbientePagamento.Crea();
        var corpo = Evento(a.Id);
        Assert.Equal(200, await Esegui(a, corpo, Firma(corpo)));
        Assert.Equal(StatoPagamento.Pagato, (await a.Ricarica()).StatoPagamento);
    }

    [Fact]
    public async Task FirmaNonValida_400_NessunEffetto()
    {
        var a = await AmbientePagamento.Crea();
        var corpo = Evento(a.Id);
        Assert.Equal(400, await Esegui(a, corpo, null));
        Assert.Equal(400, await Esegui(a, corpo, Firma(corpo, "altro")));
        Assert.Equal(400, await Esegui(a, corpo, Firma(corpo.Replace("38200", "100"))));
        Assert.Equal(StatoPagamento.DaPagare, (await a.Ricarica()).StatoPagamento);
    }

    [Fact]
    public async Task AltroTipoDiEvento_200_SenzaEffetti()
    {
        var a = await AmbientePagamento.Crea();
        var corpo = Evento(a.Id, tipo: "checkout.session.expired");
        Assert.Equal(200, await Esegui(a, corpo, Firma(corpo)));
        Assert.Equal(StatoPagamento.DaPagare, (await a.Ricarica()).StatoPagamento);
    }

    [Fact]
    public async Task PagamentoNonCompletato_200_SenzaEffetti_ConAvvisoNelLog()
    {
        var a = await AmbientePagamento.Crea();
        var corpo = Evento(a.Id, stato: "unpaid");
        var log = new LogRegistrato();
        Assert.Equal(200, await Esegui(a, corpo, Firma(corpo), log));
        Assert.Equal(StatoPagamento.DaPagare, (await a.Ricarica()).StatoPagamento);
        var (livello, testo) = Assert.Single(log.Righe);
        Assert.Equal(LogLevel.Warning, livello);
        Assert.Contains("cs_1", testo);
        Assert.Contains("unpaid", testo);
    }

    sealed class LogRegistrato : ILogger<ContrattoService>
    {
        public List<(LogLevel, string)> Righe { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Righe.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task IncidentSconosciutoOMancante_200()
    {
        var a = await AmbientePagamento.Crea();
        var corpo = Evento(Guid.NewGuid());
        Assert.Equal(200, await Esegui(a, corpo, Firma(corpo)));
        var senza = Evento(a.Id).Replace($"\"incidentId\":\"{a.Id}\",", "");
        Assert.Equal(200, await Esegui(a, senza, Firma(senza)));
        const string malformato = "non json";
        Assert.Equal(200, await Esegui(a, malformato, Firma(malformato)));
        Assert.Equal(StatoPagamento.DaPagare, (await a.Ricarica()).StatoPagamento);
    }

    [Fact]
    public async Task CorpoOltreLimite_413()
    {
        var a = await AmbientePagamento.Crea();
        var corpo = new string('x', 256 * 1024 + 1);
        Assert.Equal(413, await Esegui(a, corpo, Firma(corpo)));
    }
}
