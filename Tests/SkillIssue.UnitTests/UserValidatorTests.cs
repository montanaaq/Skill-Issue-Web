using SkillIssue.Modules.Users.Models;
using SkillIssue.Modules.Users.Validators;
using Xunit;

namespace SkillIssue.UnitTests;

public sealed class UserValidatorTests
{
    [Fact]
    public void ShouldAcceptValidRegistrationDetails()
    {
        var request = new SignUpRequest
        {
            Email = "user@example.com",
            Password = "correct-password-123",
            FullName = "Test User",
        };

        Assert.True(new SignUpRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ShouldRequireAllRegistrationFields(string? value)
    {
        var request = new SignUpRequest
        {
            Email = value,
            Password = value,
            FullName = value,
        };

        var result = new SignUpRequestValidator().Validate(request);

        Assert.False(result.IsValid);
        Assert.Equal(
            ["Email", "Password", "FullName"],
            result.Errors.Select(error => error.PropertyName)
        );
        Assert.All(result.Errors, error => Assert.Equal("required", error.ErrorCode));
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void ShouldEnforceRegistrationPasswordLength(int length, bool valid)
    {
        var request = new SignUpRequest
        {
            Email = "user@example.com",
            Password = new string('a', length),
            FullName = "Test User",
        };

        Assert.Equal(valid, new SignUpRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData("correct password-123")]
    [InlineData("correct\tpassword-123")]
    [InlineData("correct\npassword-123")]
    public void ShouldRejectWhitespaceInRegistrationPasswords(string password)
    {
        var request = new SignUpRequest
        {
            Email = "user@example.com",
            Password = password,
            FullName = "Test User",
        };

        var error = Assert.Single(new SignUpRequestValidator().Validate(request).Errors);

        Assert.Equal("Password", error.PropertyName);
        Assert.Equal("invalid", error.ErrorCode);
    }

    [Theory]
    [InlineData("user.example.com")]
    [InlineData("@example.com")]
    [InlineData("user@")]
    public void ShouldRejectInvalidEmailsForRegistrationAndSignIn(string email)
    {
        var registration = new SignUpRequest
        {
            Email = email,
            Password = "correct-password-123",
            FullName = "Test User",
        };
        var signIn = new SignInRequest { Email = email, Password = "correct-password-123" };

        Assert.Equal(
            "invalid_email",
            Assert.Single(new SignUpRequestValidator().Validate(registration).Errors).ErrorCode
        );
        Assert.Equal(
            "invalid_email",
            Assert.Single(new SignInRequestValidator().Validate(signIn).Errors).ErrorCode
        );
    }

    [Theory]
    [InlineData(254, 200, null)]
    [InlineData(255, 200, "Email")]
    [InlineData(254, 201, "FullName")]
    public void ShouldEnforceRegistrationNameAndEmailLimits(
        int emailLength,
        int nameLength,
        string? invalidField
    )
    {
        var request = new SignUpRequest
        {
            Email = new string('a', emailLength - 12) + "@example.com",
            Password = "correct-password-123",
            FullName = new string('a', nameLength),
        };

        var result = new SignUpRequestValidator().Validate(request);

        Assert.Equal(invalidField is null, result.IsValid);
        if (invalidField is not null)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(invalidField, error.PropertyName);
            Assert.Equal("too_long", error.ErrorCode);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ShouldRequireSignInCredentials(string? value)
    {
        var request = new SignInRequest { Email = value, Password = value };

        var result = new SignInRequestValidator().Validate(request);

        Assert.False(result.IsValid);
        Assert.Equal(
            new[] { "Email", "Password" },
            result.Errors.Select(error => error.PropertyName)
        );
        Assert.All(result.Errors, error => Assert.Equal("required", error.ErrorCode));
    }

    [Theory]
    [InlineData(254, true)]
    [InlineData(255, false)]
    public void ShouldEnforceTheSignInEmailLengthLimit(int length, bool valid)
    {
        var request = new SignInRequest
        {
            Email = new string('a', length - 12) + "@example.com",
            Password = "correct-password-123",
        };

        var result = new SignInRequestValidator().Validate(request);

        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal("Email", error.PropertyName);
            Assert.Equal("too_long", error.ErrorCode);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void ShouldAllowExistingShortPasswordsAtSignIn(int length, bool valid)
    {
        var request = new SignInRequest
        {
            Email = "user@example.com",
            Password = new string('a', length),
        };

        Assert.Equal(valid, new SignInRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData("https://example.com/profile", true)]
    [InlineData(" https://example.com/profile ", true)]
    [InlineData("https://example.com:443/profile", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("/profile", false)]
    [InlineData("http://example.com/profile", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("https://user:password@example.com/profile", false)]
    [InlineData("https://example.com:8443/profile", false)]
    public void ShouldAcceptOnlyPublicHttpsLinkFormats(string? value, bool valid)
    {
        Assert.Equal(valid, LinkValidation.IsValidLink(value));
    }

    [Fact]
    public void ShouldRejectLinksLongerThanFiveHundredCharacters()
    {
        Assert.False(LinkValidation.IsValidLink("https://example.com/" + new string('a', 500)));
    }

    [Fact]
    public void ShouldAllowClearingProfileSkills()
    {
        Assert.True(new UpdateSkillsRequestValidator().Validate([]).IsValid);
    }

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 3, true)]
    [InlineData(1, 4, false)]
    public void ShouldValidateProfileSkillIdsAndLevels(int id, short level, bool valid)
    {
        UpdateSkillRequest[] skills = [new() { SkillId = id, SkillLevel = level }];

        Assert.Equal(valid, new UpdateSkillsRequestValidator().Validate(skills).IsValid);
    }

    [Fact]
    public void ShouldRejectDuplicateAndNullProfileSkills()
    {
        var validator = new UpdateSkillsRequestValidator();

        Assert.False(
            validator
                .Validate([
                    new() { SkillId = 1, SkillLevel = 1 },
                    new() { SkillId = 1, SkillLevel = 2 },
                ])
                .IsValid
        );
        Assert.False(validator.Validate([null!]).IsValid);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void ShouldLimitProfileSkills(int count, bool valid)
    {
        var skills = Enumerable
            .Range(1, count)
            .Select(id => new UpdateSkillRequest { SkillId = id, SkillLevel = 1 })
            .ToArray();

        Assert.Equal(valid, new UpdateSkillsRequestValidator().Validate(skills).IsValid);
    }
}
