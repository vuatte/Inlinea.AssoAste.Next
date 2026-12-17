using System.Text.RegularExpressions;
using Inlinea.AssoAste.Backend.Features.Email;

namespace Inlinea.AssoAste.Backend.Tests.Email;

public class CatalogoEmailTests
{
    static readonly string[] Codici =
    [
        "account-attivazione", "password-reset", "accesso-magic-link", "account-gia-registrato", "contatti-staff", "affidaci-vendita-staff", "acquisto-conferma",
        "acquisto-notifica-staff", "preistruttoria-autologin", "preistruttoria-consulente", "firma-digitale-riconoscimento",
        "firma-spid-3anni", "firma-spid-1ora", "firma-spid-1mese", "videoriconoscimento", "docusign-busta",
        "contratto-avviso-staff", "contabile-respinta", "contratto-firma-assoaste", "pagamento-link", "richiesta-notifica-staff",
    ];

    public static TheoryData<string> TuttiICodici() => new(Codici);

    static IEnumerable<string> Chiavi(string? s) =>
        s is null ? [] : Regex.Matches(s, @"\{\{([A-Za-z0-9_.]+)\}\}").Select(m => m.Groups[1].Value);


    [Fact]
    public void FirmaAssoAste_AreaFirma_ImpaginazioneCliente_LinkObbligatorio()
    {
        var d = CatalogoEmail.Trova("contratto-firma-assoaste")!;
        Assert.Equal(AreaEmail.Firma, d.Area);
        Assert.Equal(Impaginazione.Cliente, d.Impaginazione);
        Assert.True(d.Campi.Single(c => c.Chiave == "Link.AreaRiservata").Obbligatorio);
    }
    [Fact]
    public void Codici_SonoQuelliAttesi_EUnici()
    {
        var reali = CatalogoEmail.Tutti.Select(d => d.Codice).ToList();
        Assert.Equal(reali.Count, reali.Distinct().Count());
        Assert.Equal(Codici.OrderBy(c => c), reali.OrderBy(c => c));
    }

    [Theory, MemberData(nameof(TuttiICodici))]
    public void OgniOriginale_UsaSoloCampiDelCatalogo_EContieneGliObbligatori(string codice)
    {
        var d = CatalogoEmail.Trova(codice)!;
        var t = d.Originale;
        var usate = new[] { t.MittenteIndirizzo, t.MittenteNome, t.RispondiA, t.A, t.Cc, t.Ccn, t.Oggetto, t.Corpo }
            .SelectMany(Chiavi).ToHashSet();
        var note = d.Campi.Select(c => c.Chiave).ToHashSet();
        Assert.Empty(usate.Except(note));
        Assert.All(d.Campi.Where(c => c.Obbligatorio), c => Assert.Contains(c.Chiave, usate));
        Assert.Equal(d.Campi.Count, note.Count);
    }

    [Fact]
    public void Blocchi_HannoCostruttore() =>
        Assert.All(CatalogoEmail.Tutti.SelectMany(d => d.Campi),
            c => Assert.Equal(c.Tipo == TipoCampo.Blocco, c.Blocco is not null));

    [Fact]
    public void TestiChiave()
    {
        var auto = CatalogoEmail.Trova("preistruttoria-autologin")!.Originale;
        Assert.Contains("abbiamo bisogno di raccogliere alcune informazioni e documenti preliminari", auto.Corpo);
        Assert.Contains("{{Link.Preistruttoria}}", auto.Corpo);

        var contatti = CatalogoEmail.Trova("contatti-staff")!.Originale;
        Assert.Equal("noreply@assoaste.it", contatti.MittenteIndirizzo);
        Assert.Equal("{{Utente.Email}}", contatti.RispondiA);

        var spid = CatalogoEmail.Trova("firma-spid-3anni")!.Originale;
        Assert.Equal("Dispositivo Firma Remota - Riconoscimento SPID/CIE (validità 3 anni)", spid.Oggetto);
        Assert.Equal("staff@assoaste.it", spid.A);

        Assert.True(CatalogoEmail.Trova("preistruttoria-consulente")!.Originale.UnaPerDestinatario);
        Assert.Equal(Impaginazione.Interna, CatalogoEmail.Trova("acquisto-notifica-staff")!.Impaginazione);
        Assert.Equal("Modulo Ordine {{Richiesta.Ticket}}", CatalogoEmail.Trova("docusign-busta")!.Originale.Oggetto);
    }

    [Fact]
    public void CcnGenerale_SoloModelliDelSito_EMaiQuelliDiAccesso()
    {
        Assert.All(CatalogoEmail.Tutti.Where(d => d.Originale.CcnGenerale), d => Assert.Equal(AreaEmail.Sito, d.Area));
        string[] accesso = ["account-attivazione", "password-reset", "accesso-magic-link", "account-gia-registrato"];
        Assert.All(accesso, c => Assert.False(CatalogoEmail.Trova(c)!.Originale.CcnGenerale));
    }

    [Fact]
    public void Trova_CodiceSconosciuto_Null() => Assert.Null(CatalogoEmail.Trova("boh"));

    [Fact]
    public void Esempio_HaUnValorePerOgniCampoTestoEUnElencoPerOgniBlocco()
    {
        var d = CatalogoEmail.Trova("preistruttoria-consulente")!;
        var c = CatalogoEmail.Esempio(d);
        Assert.All(d.Campi.Where(x => x.Tipo != TipoCampo.Blocco), x => Assert.False(string.IsNullOrEmpty(c.Valori[x.Chiave])));
        Assert.NotEmpty(c.Elenchi["Elenco.Servizi"]);
    }
}
