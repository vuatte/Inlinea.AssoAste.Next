using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Import;

namespace Inlinea.AssoAste.Backend.Tests.Import;

public class StatoDaCrmTests
{
    const StatoContratto Firmato = StatoContratto.Firmato, Inviato = StatoContratto.Inviato;
    const StatoPagamento Pagato = StatoPagamento.Pagato, Stripe = StatoPagamento.DaPagare;

    [Fact] public void Annullata_PrevaleSuTutto() => Assert.Equal(7, StatoDaCrm.Calcola(2, true, Firmato, Pagato, true));
    [Fact] public void Risolta_Completata() => Assert.Equal(6, StatoDaCrm.Calcola(1, true, Firmato, Pagato, true));
    [Fact] public void LavorazioneIniziata() => Assert.Equal(5, StatoDaCrm.Calcola(0, true, null, null, null));
    [Fact] public void ContrattoNonFirmato_InAttesaAttivazione() => Assert.Equal(2, StatoDaCrm.Calcola(0, false, Inviato, Pagato, true));
    [Fact] public void PagamentoNonPagato_InAttesaAttivazione() => Assert.Equal(2, StatoDaCrm.Calcola(0, false, Firmato, Stripe, true));
    [Fact] public void ContrattoEPagamentoAssenti_InAttesaAttivazione() => Assert.Equal(2, StatoDaCrm.Calcola(0, false, null, null, null));

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void Attivata_PreistruttoriaNonCompletata_InAcquisizioneDati(bool? completata) =>
        Assert.Equal(3, StatoDaCrm.Calcola(0, false, Firmato, Pagato, completata));

    [Fact] public void Attivata_PreistruttoriaCompletata_InLavorazione() => Assert.Equal(4, StatoDaCrm.Calcola(0, false, Firmato, Pagato, true));
}
