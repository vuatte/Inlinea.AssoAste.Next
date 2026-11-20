using System.Collections.Concurrent;

namespace Inlinea.AssoAste.Code;

/// <summary>
/// Come CacheHelper del sito legacy: "/percorso?v=&lt;ticks della data di modifica&gt;", così gli statici in cache 30 giorni
/// si aggiornano quando cambia il file. Stesso nome e firma: le viste copiate dal legacy non cambiano.
/// </summary>
public static class CacheHelper
{
    // shortcut: stato statico configurato in Program, sostituire con IFileVersionProvider iniettato se servono più istanze
    static string _webRoot = "";
    static bool _sviluppo;
    static readonly ConcurrentDictionary<string, (DateTime Data, string Url)> Cache = new();

    public static void Configura(string webRoot, bool sviluppo)
    {
        _webRoot = webRoot;
        _sviluppo = sviluppo;
        Cache.Clear();
    }

    public static string CacheFile(string rootRelativePath)
    {
        // In sviluppo il legacy restituiva il percorso nudo (Request.IsLocal)
        if (_sviluppo) return rootRelativePath;
        var file = Path.Combine(_webRoot, rootRelativePath.TrimStart('/', '~').Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(file)) return rootRelativePath;
        var data = File.GetLastWriteTimeUtc(file);
        if (Cache.TryGetValue(rootRelativePath, out var c) && c.Data == data) return c.Url;
        var url = rootRelativePath + "?v=" + data.Ticks;
        Cache[rootRelativePath] = (data, url);
        return url;
    }
}
