using SkillIssue.Modules.Users.Services;
using Xunit;

namespace SkillIssue.UnitTests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void ShouldVerifyTheOriginalPassword()
    {
        string hash = PasswordHasher.Hash("correct-password-123");

        Assert.True(PasswordHasher.Verify("correct-password-123", hash));
        Assert.False(PasswordHasher.Verify("incorrect-password-123", hash));
    }

    [Fact]
    public void ShouldSaltEachPasswordIndependently()
    {
        string first = PasswordHasher.Hash("correct-password-123");
        string second = PasswordHasher.Hash("correct-password-123");

        Assert.NotEqual(first, second);
        Assert.True(PasswordHasher.Verify("correct-password-123", first));
        Assert.True(PasswordHasher.Verify("correct-password-123", second));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pbkdf2-sha256$600000")]
    [InlineData(
        "sha256$600000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
    )]
    [InlineData(
        "pbkdf2-sha256$invalid$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
    )]
    [InlineData(
        "pbkdf2-sha256$0$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
    )]
    [InlineData(
        "pbkdf2-sha256$1000001$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
    )]
    [InlineData("pbkdf2-sha256$600000$invalid$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("pbkdf2-sha256$600000$AA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    [InlineData("pbkdf2-sha256$600000$AAAAAAAAAAAAAAAAAAAAAA==$invalid")]
    [InlineData("pbkdf2-sha256$600000$AAAAAAAAAAAAAAAAAAAAAA==$AA==")]
    public void ShouldRejectMalformedStoredHashes(string hash)
    {
        Assert.False(PasswordHasher.Verify("correct-password-123", hash));
    }

    [Fact]
    public void ShouldRejectNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => PasswordHasher.Hash(null!));
        Assert.Throws<ArgumentNullException>(() => PasswordHasher.Verify(null!, "hash"));
        Assert.Throws<ArgumentNullException>(() => PasswordHasher.Verify("password", null!));
    }
}
