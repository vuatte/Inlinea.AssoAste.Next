using System.Text;
using Inlinea.AssoAste.Backend.Storage;

namespace Inlinea.AssoAste.Backend.Tests;

public sealed class AllegatoStorageTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-test-" + Guid.NewGuid().ToString("N"));
    FileSystemAllegatoStorage Storage => new(_radice);
    static MemoryStream Bytes(string s) => new(Encoding.UTF8.GetBytes(s));

    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    [Theory]
    [InlineData("CAS-01234-ABC123", "01000")]
    [InlineData("CAS-00999-ABC123", "00000")]
    [InlineData("CAS-12000-ABC123", "12000")]
    [InlineData("boh", "other")]
    public void Gruppo_RaggruppaPerMigliaia(string ticket, string atteso) => Assert.Equal(atteso, FileSystemAllegatoStorage.Gruppo(ticket));

    [Fact]
    public async Task SalvaEApri_RestituisceLoStessoContenuto()
    {
        var rel = await Storage.Salva("CAS-01234-ABC123", "ContabileBonifico.pdf", Bytes("ciao"));
        Assert.Equal(Path.Combine("01000", "CAS-01234-ABC123", "ContabileBonifico.pdf"), rel);
        using var r = new StreamReader(Storage.Apri(rel));
        Assert.Equal("ciao", r.ReadToEnd());
    }

    [Fact]
    public async Task StessoNome_NonSovrascrive()
    {
        var a = await Storage.Salva("CAS-01234-ABC123", "f.pdf", Bytes("uno"));
        var b = await Storage.Salva("CAS-01234-ABC123", "f.pdf", Bytes("due"));
        Assert.NotEqual(a, b);
        using var r = new StreamReader(Storage.Apri(a));
        Assert.Equal("uno", r.ReadToEnd());
    }

    [Fact]
    public async Task NomeConPercorso_VieneRidottoAlSoloNomeFile()
    {
        var rel = await Storage.Salva("CAS-01234-ABC123", @"..\..\fuori.txt", Bytes("x"));
        Assert.Equal("fuori.txt", Path.GetFileName(rel));
        Assert.StartsWith(_radice, Path.GetFullPath(Path.Combine(_radice, rel)));
    }

    [Fact]
    public void Apri_ConPercorsoFuoriRadice_Rifiutato() =>
        Assert.Throws<InvalidOperationException>(() => Storage.Apri(@"..\..\Windows\win.ini"));

    [Fact]
    public async Task Elimina_CancellaIlFile()
    {
        var rel = Path.Combine("modelli-email", "x", "a.txt");
        await Storage.Sovrascrivi(rel, Bytes("ciao"));
        Storage.Elimina(rel);
        Assert.False(Storage.Esiste(rel, 4));
    }

    [Fact]
    public void Elimina_FileAssente_NonLancia() => Storage.Elimina(Path.Combine("modelli-email", "x", "nessuno.txt"));

    [Fact]
    public void Elimina_ConPercorsoFuoriRadice_Rifiutato() =>
        Assert.Throws<InvalidOperationException>(() => Storage.Elimina(@"..\..\x.txt"));
}
