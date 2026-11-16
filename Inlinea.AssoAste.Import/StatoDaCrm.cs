using Inlinea.AssoAste.Backend.Data;

namespace Inlinea.AssoAste.Import;

/// <summary>
/// Stato della richiesta ricavato dai campi del CRM, con la stessa priorità che usa il sito
/// (Views/ListaTicket/Index.cshtml; spec 2026-11-11 sez. 4b). Restituisce l'Id di StatoIncident del seed.
/// </summary>
public static class StatoDaCrm
{
    const int InAttesaAttivazione = 2, InAcquisizioneDati = 3, InLavorazione = 4, LavorazioneIniziata = 5, Completata = 6, Annullata = 7;

    public static int Calcola(int stateCode, bool lavorazioneIniziata, StatoContratto? contratto, StatoPagamento? pagamento, bool? preistruttoriaCompletata)
    {
        if (stateCode == 2) return Annullata;
        if (stateCode == 1) return Completata;
        if (lavorazioneIniziata) return LavorazioneIniziata;
        // Contratto e pagamento sono condizioni parallele: servono entrambe.
        if (contratto != StatoContratto.Firmato || pagamento != StatoPagamento.Pagato) return InAttesaAttivazione;
        return preistruttoriaCompletata == true ? InLavorazione : InAcquisizioneDati;
    }
}
