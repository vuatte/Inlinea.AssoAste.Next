using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Richieste;

namespace Inlinea.AssoAste.Backend.Tests;

public class PagamentoCrmTests
{
    [Theory]
    [InlineData(806350000, MetodoPagamento.Carta, StatoPagamento.DaPagare, null)]
    [InlineData(806350001, MetodoPagamento.Bonifico, StatoPagamento.DaPagare, null)]
    [InlineData(806350002, null, StatoPagamento.Pagato, null)]
    [InlineData(806350003, null, StatoPagamento.DaPagare, StatoContratto.Rifiutato)]
    public void DaCrm_ConverteIValori(int crm, MetodoPagamento? metodo, StatoPagamento stato, StatoContratto? contratto)
    {
        var i = Esegui(crm, null);
        Assert.Equal(metodo, i.MetodoPagamento);
        Assert.Equal(metodo, i.PreferenzaPagamento);
        Assert.Equal(stato, i.StatoPagamento);
        Assert.Equal(contratto, i.Contratto);
    }

    [Fact]
    public void DaCrm_CopiaIlContrattoValido() =>
        Assert.Equal(StatoContratto.Firmato, Esegui(806350002, 806350002).Contratto);

    [Fact]
    public void PagamentoCrm_CartaLink_MappatoComeStripe() =>
        Assert.Equal(PagamentoCrm.VersoCrm(new Incident { MetodoPagamento = MetodoPagamento.Carta }),
            PagamentoCrm.VersoCrm(new Incident { MetodoPagamento = MetodoPagamento.CartaLink }));

    [Fact]
    public void VersoCrm_PagatoPrevaleSulMetodo() =>
        Assert.Equal(806350002, PagamentoCrm.VersoCrm(new Incident { MetodoPagamento = MetodoPagamento.Bonifico, StatoPagamento = StatoPagamento.Pagato }));

    [Fact]
    public void VersoCrm_SenzaMetodoUsaLaPreferenza() =>
        Assert.Equal(806350001, PagamentoCrm.VersoCrm(new Incident { PreferenzaPagamento = MetodoPagamento.Bonifico }));

    [Fact]
    public void VersoCrm_ContrattoRifiutato_DaRifiutato() =>
        Assert.Equal(806350003, PagamentoCrm.VersoCrm(new Incident { Contratto = StatoContratto.Rifiutato }));

    [Fact]
    public void ContrattoVersoCrm_RifiutatoDiventaInviato() =>
        Assert.Equal(806350001, PagamentoCrm.ContrattoVersoCrm(StatoContratto.Rifiutato));

    static Incident Esegui(int? pagamento, int? contratto)
    {
        var i = new Incident();
        PagamentoCrm.DaCrm(i, pagamento, contratto);
        return i;
    }
}
