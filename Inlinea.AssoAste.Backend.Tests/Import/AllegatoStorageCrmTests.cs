using System.Text;
using Inlinea.AssoAste.Backend.Storage;

namespace Inlinea.AssoAste.Backend.Tests.Import;

public class AllegatoStorageCrmTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "allegati-test-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    static MemoryStream Testo(string s) => new(Encoding.UTF8.GetBytes(s));

    [Fact]
    public void PercorsoNotaCrm_CartellaCrmDelTicket_NomeRipulito()
    {
        var g = Guid.NewGuid();
        Assert.Equal(Path.Combine("01000", "CAS-01234-ABC", "crm", $"{g:N}_b.pdf"),
            FileSystemAllegatoStorage.PercorsoNotaCrm("CAS-01234-ABC", g, "a/../b.pdf"));
    }

    [Fact]
    public async Task Sovrascrivi_DueVolte_UnSoloFileConIlSecondoContenuto()
    {
        IAllegatoStorage s = new FileSystemAllegatoStorage(_radice);
        var rel = FileSystemAllegatoStorage.PercorsoNotaCrm("CAS-00001-X", Guid.NewGuid(), "c.txt");
        await s.Sovrascrivi(rel, Testo("primo"));
        await s.Sovrascrivi(rel, Testo("secondo"));
        var cartella = Path.GetDirectoryName(Path.Combine(_radice, rel))!;
        Assert.Single(Directory.GetFiles(cartella));
        Assert.Equal("secondo", File.ReadAllText(Path.Combine(_radice, rel)));
    }

    [Fact]
    public async Task Esiste_ConfrontaLaDimensione()
    {
        IAllegatoStorage s = new FileSystemAllegatoStorage(_radice);
        var rel = FileSystemAllegatoStorage.PercorsoNotaCrm("CAS-00001-X", Guid.NewGuid(), "c.txt");
        Assert.False(s.Esiste(rel, 5));
        await s.Sovrascrivi(rel, Testo("12345"));
        Assert.True(s.Esiste(rel, 5));
        Assert.False(s.Esiste(rel, 6));
    }

    [Fact]
    public async Task Sovrascrivi_FuoriDallaRadice_Rifiutato()
    {
        IAllegatoStorage s = new FileSystemAllegatoStorage(_radice);
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Sovrascrivi(Path.Combine("..", "fuori.txt"), Testo("x")));
    }
}
