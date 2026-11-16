using Inlinea.AssoAste.Import;

namespace Inlinea.AssoAste.Backend.Tests.Import;

public class NumerazioneTests
{
    static readonly string?[] Ticket = ["CAS-01234-AB", "CAS-00007-X", null, "strano"];

    [Fact] public void ProssimoNumero_DopoIlTicketCrmPiuAlto() => Assert.Equal(1235, Numerazione.ProssimoNumero(Ticket, 0));
    [Fact] public void ProssimoNumero_NonScendeSottoIlNumeroAttuale() => Assert.Equal(5001, Numerazione.ProssimoNumero(Ticket, 5000));
    [Fact] public void ProssimoNumero_NessunTicket_Uno() => Assert.Equal(1, Numerazione.ProssimoNumero([], 0));
}
