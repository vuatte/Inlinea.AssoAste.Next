using System.Security.Cryptography;
using System.Text;
using Inlinea.AssoAste.Backend.Features.Pagamento;

namespace Inlinea.AssoAste.Backend.Tests;

public class StripeFirmaTests
{
    const string Segreto = "whsec_test";
    static readonly DateTimeOffset Adesso = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    static readonly byte[] Corpo = "{\"type\":\"checkout.session.completed\"}"u8.ToArray();

    static string V1(byte[] corpo, long t, string segreto = Segreto) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(segreto), Encoding.UTF8.GetBytes($"{t}.").Concat(corpo).ToArray())).ToLowerInvariant();

    static string Intestazione(long t, params string[] v1) => $"t={t}," + string.Join(",", v1.Select(v => "v1=" + v));

    [Fact]
    public void Valida_FirmaCorretta_True()
    {
        var t = Adesso.ToUnixTimeSeconds();
        Assert.True(StripeFirma.Valida(Corpo, Intestazione(t, V1(Corpo, t)), Segreto, Adesso));
    }

    [Fact]
    public void Valida_CorpoAlterato_False()
    {
        var t = Adesso.ToUnixTimeSeconds();
        Assert.False(StripeFirma.Valida("{\"type\":\"altro\"}"u8, Intestazione(t, V1(Corpo, t)), Segreto, Adesso));
    }

    [Theory]
    [InlineData(-301)]
    [InlineData(301)]
    public void Valida_TimestampOltre300s_False(int scarto)
    {
        var t = Adesso.ToUnixTimeSeconds() + scarto;
        Assert.False(StripeFirma.Valida(Corpo, Intestazione(t, V1(Corpo, t)), Segreto, Adesso));
    }

    [Theory]
    [InlineData(-300)]
    [InlineData(300)]
    public void Valida_TimestampEntro300s_True(int scarto)
    {
        var t = Adesso.ToUnixTimeSeconds() + scarto;
        Assert.True(StripeFirma.Valida(Corpo, Intestazione(t, V1(Corpo, t)), Segreto, Adesso));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    public void Valida_IntestazioneAssenteOMalformata_False(string? h) =>
        Assert.False(StripeFirma.Valida(Corpo, h, Segreto, Adesso));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Valida_SegretoVuoto_False(string? segreto)
    {
        var t = Adesso.ToUnixTimeSeconds();
        Assert.False(StripeFirma.Valida(Corpo, Intestazione(t, V1(Corpo, t, "")), segreto, Adesso));
    }

    [Fact]
    public void Valida_PiuFirmeV1_UnaGiusta_True()
    {
        var t = Adesso.ToUnixTimeSeconds();
        Assert.True(StripeFirma.Valida(Corpo, Intestazione(t, V1(Corpo, t, "vecchio"), V1(Corpo, t)), Segreto, Adesso));
    }

    [Fact]
    public void Valida_SegretoSbagliato_False()
    {
        var t = Adesso.ToUnixTimeSeconds();
        Assert.False(StripeFirma.Valida(Corpo, Intestazione(t, V1(Corpo, t, "altro")), Segreto, Adesso));
    }

    [Theory]
    [InlineData("zzzz")]
    [InlineData("abc")]
    [InlineData("")]
    public void Valida_V1NonEsadecimale_False(string v1)
    {
        var t = Adesso.ToUnixTimeSeconds();
        Assert.False(StripeFirma.Valida(Corpo, Intestazione(t, v1), Segreto, Adesso));
    }
}
