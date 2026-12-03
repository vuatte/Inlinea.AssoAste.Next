using Inlinea.AssoAste.Backend.Data;

namespace Inlinea.AssoAste.Backend.Features.Richieste;

/// <summary>Conversione tra il modello del pagamento e i valori del CRM (var_pagamento / var_contratto): import e DTO verso il sito.</summary>
public static class PagamentoCrm
{
    public const int Stripe = 806350000, Manuale = 806350001, Pagato = 806350002, Rifiutato = 806350003;

    public static void DaCrm(Incident i, int? varPagamento, int? varContratto)
    {
        if (varContratto is { } c && Enum.IsDefined((StatoContratto)c) && (StatoContratto)c != StatoContratto.Rifiutato)
            i.Contratto = (StatoContratto)c;
        MetodoPagamento? metodo = varPagamento switch { Stripe => MetodoPagamento.Carta, Manuale => MetodoPagamento.Bonifico, _ => null };
        i.MetodoPagamento = i.PreferenzaPagamento = metodo;
        i.StatoPagamento = varPagamento == Pagato ? StatoPagamento.Pagato : StatoPagamento.DaPagare;
        // Nel CRM il rifiuto della busta finiva sul pagamento; qui è uno stato del contratto.
        if (varPagamento == Rifiutato) i.Contratto = StatoContratto.Rifiutato;
    }

    public static int? VersoCrm(Incident i)
    {
        if (i.StatoPagamento == StatoPagamento.Pagato) return Pagato;
        if (i.Contratto == StatoContratto.Rifiutato) return Rifiutato;
        return (i.MetodoPagamento ?? i.PreferenzaPagamento) switch
        {
            MetodoPagamento.Carta or MetodoPagamento.CartaLink => Stripe,
            MetodoPagamento.Bonifico => Manuale,
            _ => null,
        };
    }

    /// <summary>Il sito non conosce "Rifiutato" sul contratto: lo vede come ancora inviato.</summary>
    public static int? ContrattoVersoCrm(StatoContratto? c) =>
        c == StatoContratto.Rifiutato ? (int)StatoContratto.Inviato : (int?)c;
}
