using System.Text.Json;
using Inlinea.AssoAste.Backend.Data;
using Inlinea.AssoAste.Backend.Features.Richieste;

namespace Inlinea.AssoAste.Backend.Tests;

public class RichiesteContractTests
{
    [Fact]
    public void Bind_EstraeIlGuidDalRiferimentoOData()
    {
        var g = Guid.NewGuid();
        Assert.Equal(g, RichiesteContract.Bind($"/contacts({g})"));
        Assert.Null(RichiesteContract.Bind(null));
        Assert.Null(RichiesteContract.Bind("/contacts(non-un-guid)"));
    }

    [Fact]
    public void TicketNumber_MantienaIlFormatoCheIlSitoSiAspetta()
    {
        // Il sito legge le cifre 4..9 ("CAS-01234-...") per scegliere la cartella degli allegati.
        var t = RichiesteContract.TicketNumber(new Incident { Numero = 1234 });
        Assert.StartsWith("CAS-01234-", t);
        Assert.Equal("CAS-99999-ABC123", RichiesteContract.TicketNumber(new Incident { TicketNumberCrm = "CAS-99999-ABC123" }));
    }

    [Theory]
    [InlineData(2, "0", "1")] [InlineData(5, "0", "1")] [InlineData(6, "1", "5")] [InlineData(7, "2", "6")]
    public void CodiciCrm_DaStato(int statoId, string state, string status) =>
        Assert.Equal((state, status), RichiesteContract.CodiciCrm(statoId));

    [Fact]
    public void Patch_PagamentoEContratto_Ignorati()
    {
        var i = new Incident { Titolo = "T", StatoPagamento = StatoPagamento.DaPagare, Contratto = StatoContratto.Inviato };
        RichiesteContract.Applica(i, JsonSerializer.Deserialize<IncidentDto>("""{"var_pagamento":806350002,"var_contratto":806350002,"title":"N"}""")!);
        Assert.Equal(StatoPagamento.DaPagare, i.StatoPagamento);
        Assert.Equal(StatoContratto.Inviato, i.Contratto);
        Assert.Equal("N", i.Titolo);
    }

    [Fact]
    public void Dto_PagamentoEContrattoInFormatoCrm()
    {
        var d = RichiesteContract.ToDto(new Incident { StatoId = 2, StatoPagamento = StatoPagamento.Pagato, Contratto = StatoContratto.Rifiutato }, null);
        Assert.Equal(806350002, d.Pagamento);
        Assert.Equal(806350001, d.Contratto);
    }

    [Fact]
    public void Dto_LavorazioneIniziataDerivataDalloStato()
    {
        Assert.Equal(806350001, RichiesteContract.ToDto(new Incident { StatoId = 5 }, null).LavorazioneIniziata);
        Assert.Equal(806350000, RichiesteContract.ToDto(new Incident { StatoId = 3 }, null).LavorazioneIniziata);
    }

    [Fact]
    public void Patch_CourtBind_ImpostaTribunale()
    {
        var corte = Guid.NewGuid();
        var i = new Incident();
        RichiesteContract.Applica(i, new IncidentDto { CourtBind = $"/var_courts({corte})" });
        Assert.Equal(corte, i.TribunaleId);
    }
}
