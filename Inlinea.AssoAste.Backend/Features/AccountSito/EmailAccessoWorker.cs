using System.Threading.Channels;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Email;
using Microsoft.Extensions.Options;
using Serilog;

namespace Inlinea.AssoAste.Backend.Features.AccountSito;

/// <summary>Email di accesso da spedire: la richiesta HTTP si limita ad accodarla, cosi' i tempi non rivelano se l'indirizzo esiste.</summary>
public record RichiestaEmailAccesso(string Email, ScopoToken Scopo, string Codice, string Percorso, string ChiaveLink);

/// <summary>Coda in memoria (si perde al riavvio: l'utente puo' richiedere un nuovo link). Piena = richiesta scartata.</summary>
public class CodaEmailAccesso
{
    readonly Channel<RichiestaEmailAccesso> _canale = Channel.CreateBounded<RichiestaEmailAccesso>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    public ChannelReader<RichiestaEmailAccesso> Lettore => _canale.Reader;
    public void Accoda(RichiestaEmailAccesso r)
    {
        if (!_canale.Writer.TryWrite(r)) Log.Warning("Coda email di accesso piena: richiesta scartata");
    }
}

public class EmailAccessoWorker(CodaEmailAccesso coda, IServiceScopeFactory scopes) : BackgroundService
{
    const int MaxInvii = 3;
    static readonly TimeSpan FinestraInvii = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var r in coda.Lettore.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sp = scope.ServiceProvider;
                await Elabora(r, sp.GetRequiredService<AssoAsteDbContext>(), sp.GetRequiredService<TokenAccessoService>(), sp.GetRequiredService<EmailService>(),
                    sp.GetRequiredService<IOptions<AccountSitoOptions>>().Value, sp.GetRequiredService<TimeProvider>(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { Log.Error("Invio email {Codice} non riuscito: {Tipo}", r.Codice, ex.GetType().Name); } // niente eccezione intera: puo' contenere l'indirizzo
        }
    }

    /// <summary>Un elemento: utente inesistente o limite di 3 email ogni 15 minuti = niente; altrimenti emette il token e invia.</summary>
    public static async Task Elabora(RichiestaEmailAccesso r, AssoAsteDbContext db, TokenAccessoService token, EmailService email,
        AccountSitoOptions opzioni, TimeProvider clock, CancellationToken ct)
    {
        var u = await AccountSitoService.Trova(db, r.Email, ct);
        if (u is null) return;
        if (await token.EmessiDal(u.Id, clock.GetUtcNow().UtcDateTime - FinestraInvii, ct) >= MaxInvii) return;
        var t = await token.Emetti(u.Id, r.Scopo, ct);
        await email.Invia(r.Codice, new ContestoEmail(
            new Dictionary<string, string?> { ["Utente.Email"] = AccountSitoService.Indirizzo(u), [r.ChiaveLink] = opzioni.Link(r.Percorso, t) },
            new Dictionary<string, IReadOnlyList<RigaElenco>>()), ct);
    }
}
