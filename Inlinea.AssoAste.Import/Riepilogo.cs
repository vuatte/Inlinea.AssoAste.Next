using System.Text;

namespace Inlinea.AssoAste.Import;

public class Conteggio
{
    public int Letti { get; set; }
    public int Creati { get; set; }
    public int Aggiornati { get; set; }
    public List<(Guid Id, string Motivo)> Scartati { get; } = [];
}

/// <summary>Esito dell'import per entity set del CRM.</summary>
public class Riepilogo
{
    public Dictionary<string, Conteggio> PerEntita { get; } = new();
    /// <summary>Record importati in passato che il CRM non restituisce più: non vengono cancellati, solo segnalati.</summary>
    public List<(string Entita, Guid Id)> SoloNelNuovoDb { get; } = [];
    /// <summary>Cose da fare a mano dopo l'import (es. riallineare la numerazione con un account con diritti).</summary>
    public List<string> Avvisi { get; } = [];
    public bool HaErrori => PerEntita.Values.Any(c => c.Scartati.Count > 0) || Avvisi.Count > 0;

    public Conteggio this[string entitySet] =>
        PerEntita.TryGetValue(entitySet, out var c) ? c : PerEntita[entitySet] = new Conteggio();

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{"Entità",-22}{"Letti",8}{"Creati",8}{"Aggiornati",12}{"Scartati",10}");
        foreach (var (k, c) in PerEntita) sb.AppendLine($"{k,-22}{c.Letti,8}{c.Creati,8}{c.Aggiornati,12}{c.Scartati.Count,10}");
        foreach (var (k, c) in PerEntita)
            foreach (var (id, motivo) in c.Scartati) sb.AppendLine($"SCARTATO {k} {id}: {motivo}");
        foreach (var (k, id) in SoloNelNuovoDb) sb.AppendLine($"SOLO NEL NUOVO DB {k} {id}");
        foreach (var a in Avvisi) sb.AppendLine($"AVVISO: {a}");
        return sb.ToString();
    }
}
