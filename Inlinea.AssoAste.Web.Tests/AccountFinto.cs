using Inlinea.AssoAste.Services;

namespace Inlinea.AssoAste.Web.Tests;

/// <summary>IAccountSito finto per i test delle pagine dell'area personale (Account, ListaTicket): registra le chiamate.</summary>
public sealed class AccountFinto : IAccountSito
{
    public static readonly Guid Stamp = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly UtenteSito Ada = new(5, "Ada", "Rossi", "ada@example.com", Stamp);

    public UtenteSito? EsitoLogin { get; set; }
    public UtenteSito? EsitoToken { get; set; } = Ada;
    public ProfiloSito? EsitoProfilo { get; set; }
    public bool PasswordAttualeGiusta { get; set; } = true;
    public bool Giu { get; set; }
    public AccountNonValidoException? Rifiuto { get; set; }
    public List<string> MagicLink { get; } = [];
    public List<string> Reset { get; } = [];
    public List<DatiRegistrazione> Registrazioni { get; } = [];
    public List<(string Token, string Scopo, string? NuovaPassword)> Consumi { get; } = [];
    public List<DatiProfilo> Aggiornamenti { get; } = [];
    public List<(string Attuale, string Nuova)> CambiPassword { get; } = [];
    public List<ConsensoSito> Tipi { get; } =
    [
        new(1, "Privacy", true, false, false), new(2, "Newsletter", false, true, false),
        new(3, "Società del gruppo", false, false, false), new(16, "Termini", true, false, false),
    ];
    public List<PraticaSito> ElencoPratiche { get; } = [];
    public Dictionary<Guid, FileScaricato> Contratti { get; } = [];
    public List<(int Utente, Guid Pratica, string NomeFile, byte[] Contenuto)> Contabili { get; } = [];
    public List<(int Utente, Guid Pratica)> Firme { get; } = [];
    public string UrlDocuSign { get; set; } = "https://demo.docusign.net/firma/xyz";

    void Controlla() { if (Giu) throw new BackendSitoException("Backend non disponibile (503)."); }
    public Task<UtenteSito?> Login(string email, string password, CancellationToken ct) { Controlla(); return Task.FromResult(EsitoLogin); }
    public Task RichiediMagicLink(string email, CancellationToken ct) { Controlla(); MagicLink.Add(email); return Task.CompletedTask; }
    public Task Registra(DatiRegistrazione d, CancellationToken ct)
    {
        Controlla();
        if (Rifiuto is not null) throw Rifiuto;
        Registrazioni.Add(d);
        return Task.CompletedTask;
    }
    public Task RichiediReset(string email, CancellationToken ct) { Controlla(); Reset.Add(email); return Task.CompletedTask; }
    public Task<UtenteSito?> ConsumaToken(string token, string scopo, string? nuovaPassword, CancellationToken ct)
    {
        Controlla();
        Consumi.Add((token, scopo, nuovaPassword));
        return Task.FromResult(EsitoToken);
    }
    public Task<ProfiloSito?> Profilo(int id, CancellationToken ct) { Controlla(); return Task.FromResult(EsitoProfilo); }
    public Task AggiornaProfilo(int id, DatiProfilo d, CancellationToken ct) { Controlla(); Aggiornamenti.Add(d); return Task.CompletedTask; }
    public Task<bool> CambiaPassword(int id, string attuale, string nuova, CancellationToken ct)
    {
        Controlla();
        CambiPassword.Add((attuale, nuova));
        return Task.FromResult(PasswordAttualeGiusta);
    }
    public Task<IReadOnlyList<ConsensoSito>> Consensi(CancellationToken ct) { Controlla(); return Task.FromResult<IReadOnlyList<ConsensoSito>>(Tipi); }
    public Task<IReadOnlyList<PraticaSito>> Pratiche(int id, CancellationToken ct) { Controlla(); return Task.FromResult<IReadOnlyList<PraticaSito>>(ElencoPratiche); }
    public Task<FileScaricato?> ContrattoPratica(int id, Guid praticaId, CancellationToken ct) { Controlla(); return Task.FromResult(Contratti.GetValueOrDefault(praticaId)); }
    public async Task CaricaContabile(int id, Guid praticaId, string nomeFile, Stream contenuto, CancellationToken ct)
    {
        Controlla();
        if (Rifiuto is not null) throw Rifiuto;
        if (ElencoPratiche.All(p => p.Id != praticaId)) throw new AccountNonValidoException("Pratica non trovata.");
        var m = new MemoryStream();
        await contenuto.CopyToAsync(m, ct);
        Contabili.Add((id, praticaId, nomeFile, m.ToArray()));
    }
    public Task<string?> UrlFirma(int id, Guid praticaId, CancellationToken ct)
    {
        Controlla();
        if (Rifiuto is not null) throw Rifiuto;
        if (ElencoPratiche.All(p => p.Id != praticaId)) throw new AccountNonValidoException("Pratica non trovata.");
        Firme.Add((id, praticaId));
        return Task.FromResult<string?>(UrlDocuSign);
    }
}

public sealed class RecaptchaFinto : IRecaptcha
{
    public bool Esito { get; set; } = true;
    public Task<bool> Valido(string? token, string azione, string? ip, CancellationToken ct) => Task.FromResult(Esito);
}
