using Inlinea.AssoAste.Backend.Features.Email;

namespace Inlinea.AssoAste.Backend.Tests.Email;

public class MotoreEmailTests
{
    static readonly DefinizioneEmail Prova = new("prova", "Prova", "", AreaEmail.Richieste, Impaginazione.Nessuna,
    [
        new("Cliente.Email", "Email", TipoCampo.Indirizzo, "a@x.it", true),
        new("Cliente.Nome", "Nome cliente", TipoCampo.Testo, "Mario"),
        new("Link.X", "Link", TipoCampo.Link, "https://e.it", true),
        new("Elenco.Y", "Elenco", TipoCampo.Blocco, "", false,
            c => c.Elenchi.TryGetValue("Elenco.Y", out var l) ? "<ul>" + string.Concat(l.Select(r => $"<li>{r.Testo}</li>")) + "</ul>" : ""),
    ],
    new("noreply@assoaste.it", "AssoAste", null, "{{Cliente.Email}}", null, null, false, false,
        "Ciao {{Cliente.Nome}}", "<p>Ciao {{Cliente.Nome}}</p><p><a href=\"{{Link.X}}\">vai</a></p>"));

    static TestoEmail Con(string corpo, string? a = null) => Prova.Originale with { Corpo = corpo, A = a ?? Prova.Originale.A };

    static ContestoEmail Ctx(params (string k, string? v)[] valori) =>
        new(valori.ToDictionary(x => x.k, x => x.v), new Dictionary<string, IReadOnlyList<RigaElenco>>());

    static ContestoEmail Base(string? nome = "Mario") => Ctx(("Cliente.Email", "a@x.it"), ("Cliente.Nome", nome), ("Link.X", "https://e.it/?a=1&b=2"));

    public static TheoryData<string> TuttiICodici() => new(CatalogoEmail.Tutti.Select(d => d.Codice));

    [Fact]
    public void Valida_ChiaveSconosciuta() =>
        Assert.Contains(MotoreEmail.Valida(Prova, Con("<p>{{Nmoe}} <a href=\"{{Link.X}}\">x</a></p>")), m => m.Contains("«Nmoe»"));

    [Fact]
    public void Valida_ObbligatorioRimosso() =>
        Assert.Contains(MotoreEmail.Valida(Prova, Con("<p>senza link</p>")), m => m.Contains("«Link»"));

    [Fact]
    public void Valida_OggettoVuoto() =>
        Assert.NotEmpty(MotoreEmail.Valida(Prova, Prova.Originale with { Oggetto = " " }));

    [Theory, MemberData(nameof(TuttiICodici))]
    public void Valida_OriginaliDelCatalogo_SonoValidi(string codice)
    {
        var d = CatalogoEmail.Trova(codice)!;
        Assert.Empty(MotoreEmail.Valida(d, d.Originale));
    }

    [Fact]
    public void Componi_ValoreConHtml_VieneEscapato()
    {
        var e = MotoreEmail.Componi(Prova, Prova.Originale, Base("<script>x</script>"));
        Assert.Contains("&lt;script&gt;", e.Html);
        Assert.DoesNotContain("<script>", e.Html);
        Assert.Equal("Ciao <script>x</script>", e.Oggetto);
    }

    [Fact]
    public void Componi_ValoreConSegnaposto_NonVieneRisostituito() =>
        Assert.Contains("{{Link.X}}", MotoreEmail.Componi(Prova, Prova.Originale, Base("{{Link.X}}")).Html);

    [Fact]
    public void Componi_ValoreSuPiuRighe_DiventaAcapo() =>
        Assert.Contains("riga1<br>riga2", MotoreEmail.Componi(Prova, Prova.Originale, Base("riga1\nriga2")).Html);

    [Fact]
    public void Sanifica_ConservaSegnapostoNelLink() =>
        Assert.Contains("href=\"{{Link.X}}\"", MotoreEmail.Sanifica("<p><a href=\"{{Link.X}}\">l</a> {{Cliente.Nome}}</p>"));

    [Fact]
    public void Sanifica_SegnapostoSeguitoDaPuntoOLettere_Intatto()
    {
        Assert.Contains("Ordine {{Richiesta.Ticket}}.</p>", MotoreEmail.Sanifica("<p>Ordine {{Richiesta.Ticket}}.</p>"));
        Assert.Contains("{{Cliente.Nome}}abc", MotoreEmail.Sanifica("<p>{{Cliente.Nome}}abc</p>"));
    }

    [Fact]
    public void Sanifica_SegnapostiAdiacenti_Intatti() =>
        Assert.Contains("{{Utente.Email}}{{Blocco.Note}}", MotoreEmail.Sanifica("<p>{{Utente.Email}}{{Blocco.Note}}</p>"));

    [Theory, MemberData(nameof(TuttiICodici))]
    public void OriginaliSanificati_RestanoValidi(string codice)
    {
        var d = CatalogoEmail.Trova(codice)!;
        Assert.Empty(MotoreEmail.Valida(d, d.Originale with { Corpo = MotoreEmail.Sanifica(d.Originale.Corpo) }));
    }

    [Fact]
    public void Valida_IndirizzoLetteraleNonValido() =>
        Assert.Contains(MotoreEmail.Valida(Prova, Prova.Originale with { Cc = "Mario Rossi" }), m => m.Contains("«Mario Rossi»"));

    [Fact]
    public void Valida_IndirizziConSegnapostoValidi() =>
        Assert.Empty(MotoreEmail.Valida(Prova, Prova.Originale with { Cc = "a@x.it; {{Cliente.Email}}", RispondiA = "{{Cliente.Email}}" }));

    [Fact]
    public void Componi_IndirizzoRisoltoNonValido_LanciaConMessaggio()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            MotoreEmail.Componi(Prova, Prova.Originale, Ctx(("Cliente.Email", "non valida"), ("Link.X", "https://e.it"))));
        Assert.Contains("«non valida»", ex.Message);
    }

    [Fact]
    public void Sanifica_RimuoveScriptEOn()
    {
        var s = MotoreEmail.Sanifica("<p onclick=\"x()\">a<script>alert(1)</script><a href=\"javascript:x()\">b</a></p>");
        Assert.DoesNotContain("script", s);
        Assert.DoesNotContain("onclick", s);
        Assert.DoesNotContain("javascript", s);
    }

    [Fact]
    public void Sanifica_ConservaStileDeiPulsanti() =>
        Assert.Contains("background-color", MotoreEmail.Sanifica("<p><a href=\"{{Link.X}}\" style=\"background-color: #007cba; color: white\">b</a></p>"));

    [Fact]
    public void Componi_LinkSegnaposto_DiventaUrl() =>
        Assert.Contains("href=\"https://e.it/?a=1&amp;b=2\"", MotoreEmail.Componi(Prova, Prova.Originale, Base()).Html);

    [Fact]
    public void Componi_BloccoDaSoloInParagrafo_SostituisceIlParagrafo()
    {
        var c = Base() with { Elenchi = new Dictionary<string, IReadOnlyList<RigaElenco>> { ["Elenco.Y"] = [new("uno")] } };
        var e = MotoreEmail.Componi(Prova, Con("<p>Lista:</p><p> {{Elenco.Y}} </p><p><a href=\"{{Link.X}}\">x</a></p>"), c);
        Assert.Contains("<ul><li>uno</li></ul>", e.Html);
        Assert.DoesNotContain("<p> <ul>", e.Html);
        Assert.DoesNotContain("<p><ul>", e.Html);
    }

    [Fact]
    public void Componi_ObbligatorioVuoto_Lancia() =>
        Assert.Contains("«Link»", Assert.Throws<InvalidOperationException>(() =>
            MotoreEmail.Componi(Prova, Prova.Originale, Ctx(("Cliente.Email", "a@x.it"), ("Link.X", "")))).Message);

    [Fact]
    public void Componi_FacoltativoVuoto_DiventaVuoto() =>
        Assert.Contains("<p>Ciao </p>", MotoreEmail.Componi(Prova, Prova.Originale, Base(null)).Html);

    [Fact]
    public void Componi_Indirizzi_SplitEDedup()
    {
        var e = MotoreEmail.Componi(Prova, Con(Prova.Originale.Corpo, "{{Cliente.Email}}; A@x.it,b@x.it"), Base());
        Assert.Equal(["a@x.it", "b@x.it"], e.A);
    }

    [Fact]
    public void Componi_ImpaginazioneCliente_HaTitoloELogo()
    {
        var e = MotoreEmail.Componi(Prova with { Impaginazione = Impaginazione.Cliente }, Prova.Originale, Base());
        Assert.Contains("<h2", e.Html);
        Assert.Contains("Ciao Mario</h2>", e.Html);
        Assert.Contains("data:image/jpeg;base64,", e.Html);
        Assert.DoesNotContain("{body}", e.Html);
    }

    [Fact]
    public void Componi_ImpaginazioneInterna_SenzaTitolo()
    {
        var e = MotoreEmail.Componi(Prova with { Impaginazione = Impaginazione.Interna }, Prova.Originale, Base());
        Assert.DoesNotContain("<h2", e.Html);
        Assert.Contains("data:image/jpeg;base64,", e.Html);
    }

    [Fact]
    public void Componi_ImpaginazioneNessuna_SoloCorpo() =>
        Assert.StartsWith("<p>Ciao Mario</p>", MotoreEmail.Componi(Prova, Prova.Originale, Base()).Html);

    [Theory, MemberData(nameof(TuttiICodici))]
    public void Componi_OgniOriginaleConEsempio_NessunSegnapostoResiduo(string codice)
    {
        var d = CatalogoEmail.Trova(codice)!;
        var e = MotoreEmail.Componi(d, d.Originale, CatalogoEmail.Esempio(d));
        Assert.DoesNotContain("{{", e.Html);
        Assert.DoesNotContain("{{", e.Oggetto);
        Assert.NotEmpty(e.A);
    }

    [Fact]
    public void InTestoSemplice_ConvertiParagrafiElencoLink()
    {
        var t = MotoreEmail.InTestoSemplice("<p>Ciao &amp; benvenuto</p><ul><li>uno</li></ul><p><a href=\"https://e.it\">qui</a></p>");
        Assert.Equal("Ciao & benvenuto\n- uno\nqui (https://e.it)", t);
    }
}
