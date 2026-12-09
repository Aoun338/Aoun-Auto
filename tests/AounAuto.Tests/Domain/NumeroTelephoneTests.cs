using AounAuto.Domain.Comptes;

namespace AounAuto.Tests.Domain;

public class NumeroTelephoneTests
{
    [Theory]
    [InlineData("22 791 940")]
    [InlineData("22791940")]
    [InlineData("+216 22 791 940")]
    [InlineData("0021622791940")]
    [InlineData("216-22.791.940")]
    public void Formats_acceptes(string saisie)
    {
        Assert.True(NumeroTelephone.TryNormaliser(saisie, out var e164));
        Assert.Equal("+21622791940", e164);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("1234")]
    [InlineData("+33612345678")]
    [InlineData("2279194a")]
    public void Formats_refuses(string? saisie)
    {
        Assert.False(NumeroTelephone.TryNormaliser(saisie, out _));
    }
}
