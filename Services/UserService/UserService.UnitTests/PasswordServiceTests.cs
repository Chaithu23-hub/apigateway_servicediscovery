using UserService.Infrastructure;

namespace UserService.UnitTests;

public sealed class PasswordServiceTests
{
    [Fact]
    public void HashAndVerify_OnlyAcceptsOriginalPassword()
    {
        var service = new Pbkdf2PasswordService();
        var hash = service.Hash("Correct-Horse-Battery");

        Assert.True(service.Verify("Correct-Horse-Battery", hash));
        Assert.False(service.Verify("incorrect", hash));
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("999999999999999999999999.AA.AA")]
    [InlineData("600000..")]
    public void Verify_RejectsMalformedStoredHashes(string hash)
    {
        var service = new Pbkdf2PasswordService();

        Assert.False(service.Verify("password", hash));
    }
}
