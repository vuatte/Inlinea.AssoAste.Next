using Inlinea.AssoAste.Code;

namespace Inlinea.AssoAste.Web.Tests;

public sealed class CacheHelperTests : IDisposable
{
    readonly string _radice = Path.Combine(Path.GetTempPath(), "assoaste-web-" + Guid.NewGuid().ToString("N"));

    public CacheHelperTests()
    {
        Directory.CreateDirectory(_radice);
        CacheHelper.Configura(_radice, sviluppo: false);
    }

    public void Dispose() { if (Directory.Exists(_radice)) Directory.Delete(_radice, true); }

    string Crea(string nome)
    {
        var p = Path.Combine(_radice, nome);
        File.WriteAllText(p, "x");
        return p;
    }

    [Fact]
    public void CacheFile_AggiungeVersioneDallaDataDelFile()
    {
        var p = Crea("x.css");
        Assert.Equal("/x.css?v=" + File.GetLastWriteTimeUtc(p).Ticks, CacheHelper.CacheFile("/x.css"));
    }

    [Fact]
    public void CacheFile_FileModificato_CambiaVersione()
    {
        var p = Crea("y.js");
        var prima = CacheHelper.CacheFile("/y.js");
        File.SetLastWriteTimeUtc(p, File.GetLastWriteTimeUtc(p).AddMinutes(1));
        Assert.NotEqual(prima, CacheHelper.CacheFile("/y.js"));
    }

    [Fact]
    public void CacheFile_FileInesistente_RestituisceIlPercorso() =>
        Assert.Equal("/manca.js", CacheHelper.CacheFile("/manca.js"));

    [Fact]
    public void CacheFile_InSviluppo_PercorsoNudo()
    {
        Crea("z.css");
        CacheHelper.Configura(_radice, sviluppo: true);
        Assert.Equal("/z.css", CacheHelper.CacheFile("/z.css"));
    }
}
