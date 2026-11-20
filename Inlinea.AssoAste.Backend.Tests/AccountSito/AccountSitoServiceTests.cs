using System.Text.RegularExpressions;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.AccountSito;
using Inlinea.AssoAste.Backend.Features.Email;
using Inlinea.AssoAste.Backend.Features.RicercheSalvate;
using Inlinea.AssoAste.Backend.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Inlinea.AssoAste.Backend.Tests.AccountSito;

public sealed class AccountSitoServiceTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-account-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    // Fuso diverso da UTC per distinguere ora locale e UTC (il vecchio sito scrive GETDATE()).
    class Orologio : TimeProvider
    {
        public DateTimeOffset Ora = new(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Ora;
        public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.CreateCustomTimeZone("t", TimeSpan.FromHours(1), "t", "t");
    }

    sealed class TrasportoFinto : IEmailTrasporto
    {
        public List<MessaggioEmail> Inviati { get; } = [];
        public Task Invia(MessaggioEmail m, CancellationToken ct) { Inviati.Add(m); return Task.CompletedTask; }
    }

    sealed class Ambiente : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    const string Pwd = "Password2024!";
    readonly TrasportoFinto _trasporto = new();
    readonly Orologio _clock = new();
    AssoAsteDbContext _db = null!;
    AccountSitoService _svc = null!;

    async Task Setup(string? ccn = null)
    {
        _db = new AssoAsteDbContext(new DbContextOptionsBuilder<AssoAsteDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await SeedModelliEmail.Esegui(_db);
        _db.TipiConsenso.AddRange(
            new TipoConsensoLegacy { Id = 1, Descrizione = "Privacy", Obbligatorio = true },
            new TipoConsensoLegacy { Id = 2, Descrizione = "Newsletter", Newsletter = true });
        await _db.SaveChangesAsync();
        var email = new EmailService(_db, _trasporto, new FileSystemAllegatoStorage(_radice),
            Options.Create(new EmailOptions { Test = new TestOptions { Attivo = false }, CcnGenerale = ccn }), new Ambiente());
        _svc = new AccountSitoService(_db, new PasswordSito(_db, _clock), new TokenAccessoService(_db, _clock), email,
            Options.Create(new AccountSitoOptions { UrlBase = "https://sito.test/" }), _clock);
    }

    async Task<AnagraficaLegacy> Utente(string email = "mario@example.com", bool attivo = true, string password = Pwd)
    {
        var u = new AnagraficaLegacy { Username = email, Email = email, Cognome = "Rossi", Nome = "Mario", Attivo = attivo, GlobalId = Guid.NewGuid() };
        _db.AnagraficheLegacy.Add(u);
        await _db.SaveChangesAsync();
        _db.PasswordLegacy.Add(new AnagraficaPwdLegacy { IdAnagrafica = u.Id, Password = PasswordSito.HashLegacy(password), DataUltimoCambioPassword = new DateTime(2025, 1, 1) });
        await _db.SaveChangesAsync();
        return u;
    }

    static DatiRegistrazione Dati(string email = "nuovo@example.com", Dictionary<int, bool>? consensi = null, string? telefono = "333") =>
        new("Luca", "Bianchi", email, telefono, "BNCLCU80A01H501Z", Pwd, consensi ?? new() { [1] = true, [2] = false });

    string TokenInviato(int indice = -1)
    {
        var m = _trasporto.Inviati[indice < 0 ? _trasporto.Inviati.Count + indice : indice];
        return Regex.Match(m.Email.Html, @"token=([A-Za-z0-9_-]+)").Groups[1].Value;
    }

    [Fact]
    public async Task Login_EmailConMaiuscoleESpazi_StessoUtente()
    {
        await Setup();
        var u = await Utente();
        var r = await _svc.Login("  Mario@Example.COM ", Pwd, default);
        Assert.Equal(u.Id, r!.Id);
    }

    [Fact]
    public async Task Login_PasswordErrata_Null()
    {
        await Setup();
        await Utente();
        Assert.Null(await _svc.Login("mario@example.com", "Sbagliata123", default));
        Assert.Null(await _svc.Login("nessuno@example.com", Pwd, default));
    }

    [Fact]
    public async Task MagicLink_UtenteInesistente_NessunaEmailNessunErrore()
    {
        await Setup();
        await _svc.RichiediMagicLink("nessuno@example.com", default);
        Assert.Empty(_trasporto.Inviati);
    }

    [Fact]
    public async Task MagicLink_InviaLinkConUrlBase()
    {
        await Setup();
        await Utente();
        await _svc.RichiediMagicLink("Mario@example.com", default);
        var m = Assert.Single(_trasporto.Inviati).Email;
        Assert.Equal(["mario@example.com"], m.A);
        Assert.Matches(@"https://sito\.test/Account/Accedi\?token=[A-Za-z0-9_-]{40,}", m.Html);
    }

    [Fact]
    public async Task MagicLink_QuartaRichiestaIn15Minuti_NonInvia()
    {
        await Setup();
        await Utente();
        for (var i = 0; i < 4; i++) await _svc.RichiediMagicLink("mario@example.com", default);
        Assert.Equal(3, _trasporto.Inviati.Count);
        _clock.Ora = _clock.Ora.AddMinutes(16);
        await _svc.RichiediMagicLink("mario@example.com", default);
        Assert.Equal(4, _trasporto.Inviati.Count);
    }

    [Fact]
    public async Task MagicLink_UtenteMaiAttivato_ConsumaEAttiva()
    {
        await Setup();
        var u = await Utente(attivo: false);
        await _svc.RichiediMagicLink("mario@example.com", default);
        var r = await _svc.ConsumaToken(TokenInviato(), ScopoToken.MagicLink, null, default);
        Assert.Equal(u.Id, r!.Id);
        Assert.True((await _db.AnagraficheLegacy.AsNoTracking().SingleAsync()).Attivo);
        Assert.Null(await _svc.ConsumaToken(TokenInviato(), ScopoToken.MagicLink, null, default)); // monouso
    }

    [Fact]
    public async Task Reset_UtenteMaiAttivato_ImpostaPasswordEAttiva()
    {
        await Setup();
        await Utente(attivo: false);
        await _svc.RichiediReset("mario@example.com", default);
        Assert.Contains("/Account/ResetPassword?token=", _trasporto.Inviati[0].Email.Html);
        await _svc.ConsumaToken(TokenInviato(), ScopoToken.Reset, "NuovaPassword99", default);
        Assert.NotNull(await _svc.Login("mario@example.com", "NuovaPassword99", default));
    }

    [Fact]
    public async Task Registra_EmailNuova_AnagraficaNonAttivaContattoCollegatoConsensiEmailAttivazione()
    {
        await Setup();
        await _svc.Registra(Dati("  Nuovo@Example.com "), default);
        var a = await _db.AnagraficheLegacy.SingleAsync();
        Assert.False(a.Attivo);
        Assert.Equal("nuovo@example.com", a.Username);
        Assert.Equal("nuovo@example.com", a.Email);
        Assert.Equal("Bianchi", a.Cognome);
        Assert.NotEqual(Guid.Empty, a.GlobalId);
        Assert.Equal(_clock.GetLocalNow().DateTime, a.DataCreazione); // ora locale, come GETDATE() del vecchio sito
        var c = await _db.Contatti.SingleAsync();
        Assert.Equal(a.GlobalId, c.AnagraficaGlobalId);
        Assert.Equal(c.Id, a.ContactId);
        Assert.Equal("333", c.Cellulare);
        var consensi = await _db.ConsensiUtente.Where(x => x.IdAnagrafica == a.GlobalId).OrderBy(x => x.IdConsenso).ToListAsync();
        Assert.Equal([true, false], consensi.Select(x => x.Attivo));
        Assert.All(consensi, x => { Assert.Equal(_clock.GetLocalNow().DateTime, x.DataInizio); Assert.Equal(new DateTime(9999, 12, 31), x.DataFine); });
        Assert.Contains("/Account/ConfermaRegistrazione?token=", Assert.Single(_trasporto.Inviati).Email.Html);
        Assert.Null(await _svc.Login("nuovo@example.com", Pwd, default)); // non attivo finche' non conferma
        Assert.NotNull(await _svc.ConsumaToken(TokenInviato(), ScopoToken.Attivazione, null, default));
        Assert.NotNull(await _svc.Login("nuovo@example.com", Pwd, default));
    }

    [Fact]
    public async Task Registra_EmailEsistente_NessunaNuovaAnagrafica_EmailGiaRegistrato()
    {
        await Setup();
        await Utente("mario@example.com");
        await _svc.Registra(Dati("Mario@example.com"), default);
        Assert.Single(await _db.AnagraficheLegacy.ToListAsync());
        Assert.Equal("Hai già un account AssoAste", Assert.Single(_trasporto.Inviati).Email.Oggetto);
        Assert.Empty(_db.ConsensiUtente); // dati dell'utente esistente intatti
    }

    [Fact]
    public async Task Registra_ConsensoObbligatorioMancante_Lancia()
    {
        await Setup();
        await Assert.ThrowsAsync<AccountNonValidoException>(() => _svc.Registra(Dati(consensi: new() { [1] = false }), default));
        Assert.Empty(_db.AnagraficheLegacy);
    }

    [Fact]
    public async Task Registra_EmailTroppoLunga_CognomeMancante_Lancia()
    {
        await Setup();
        var lunga = new string('a', 46) + "@x.it";
        await Assert.ThrowsAsync<AccountNonValidoException>(() => _svc.Registra(Dati(lunga), default));
        await Assert.ThrowsAsync<AccountNonValidoException>(() => _svc.Registra(Dati() with { Cognome = " " }, default));
    }

    [Fact]
    public async Task Registra_ContattoEsistente_CollegatoNonDuplicato()
    {
        await Setup();
        var esistente = new Contatto { Email = "Nuovo@example.com", Nome = "Luca" };
        _db.Contatti.Add(esistente);
        await _db.SaveChangesAsync();
        await _svc.Registra(Dati(), default);
        var c = await _db.Contatti.SingleAsync();
        var a = await _db.AnagraficheLegacy.SingleAsync();
        Assert.Equal(esistente.Id, a.ContactId);
        Assert.Equal(a.GlobalId, c.AnagraficaGlobalId);
    }

    [Fact]
    public async Task ConsumaToken_Reset_SenzaPasswordValida_LanciaENonConsuma()
    {
        await Setup();
        await Utente();
        await _svc.RichiediReset("mario@example.com", default);
        var t = TokenInviato();
        await Assert.ThrowsAsync<AccountNonValidoException>(() => _svc.ConsumaToken(t, ScopoToken.Reset, "corta", default));
        Assert.NotNull(await _svc.ConsumaToken(t, ScopoToken.Reset, "NuovaPassword99", default));
    }

    [Fact]
    public async Task ConsumaToken_Reset_CambiaStampEInvalidaGliAltriToken()
    {
        await Setup();
        await Utente();
        var prima = (await _svc.Login("mario@example.com", Pwd, default))!.Stamp;
        await _svc.RichiediMagicLink("mario@example.com", default);
        await _svc.RichiediReset("mario@example.com", default);
        var r = await _svc.ConsumaToken(TokenInviato(), ScopoToken.Reset, "NuovaPassword99", default);
        Assert.NotEqual(prima, r!.Stamp);
        Assert.Null(await _svc.ConsumaToken(TokenInviato(0), ScopoToken.MagicLink, null, default));
    }

    [Fact]
    public async Task AggiornaProfilo_AggiornaAnagraficaContattoEConsensi()
    {
        await Setup();
        await _svc.Registra(Dati(), default);
        var id = (await _db.AnagraficheLegacy.SingleAsync()).Id;
        await _svc.AggiornaProfilo(id, new DatiProfilo("Gigi", "Verdi", "444", "VRDGGI80A01H501Z", new Dictionary<int, bool> { [2] = true }), default);
        var p = (await _svc.Profilo(id, default))!;
        Assert.Equal(("Gigi", "Verdi", "444", "VRDGGI80A01H501Z"), (p.Nome, p.Cognome, p.Telefono, p.CodiceFiscale));
        Assert.Equal([true, true], p.Consensi.OrderBy(c => c.Id).Select(c => c.Attivo)); // il privacy obbligatorio resta
        Assert.Equal("Verdi", (await _db.Contatti.SingleAsync()).Cognome);
        Assert.Equal("nuovo@example.com", p.Email);
    }

    [Fact]
    public async Task CambiaPassword_AttualeErrata_False()
    {
        await Setup();
        var u = await Utente();
        Assert.False(await _svc.CambiaPassword(u.Id, "Sbagliata123", "NuovaPassword99", default));
        Assert.True(await _svc.CambiaPassword(u.Id, Pwd, "NuovaPassword99", default));
        Assert.NotNull(await _svc.Login("mario@example.com", "NuovaPassword99", default));
    }

    [Fact]
    public async Task EmailAccesso_SenzaCcnGenerale()
    {
        await Setup(ccn: "ccn@x.it");
        await Utente();
        await _svc.RichiediMagicLink("mario@example.com", default);
        Assert.Empty(Assert.Single(_trasporto.Inviati).Email.Ccn);
    }
}
