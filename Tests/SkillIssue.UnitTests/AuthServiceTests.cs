using System.Security.Cryptography;
using NSubstitute;
using SkillIssue.Modules.Users.Models;
using SkillIssue.Modules.Users.Repositories;
using SkillIssue.Modules.Users.Services;
using Xunit;

namespace SkillIssue.UnitTests;

public sealed class AuthServiceTests
{
    private const string Token = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ISessionRepository _sessions = Substitute.For<ISessionRepository>();

    [Fact]
    public async Task ShouldTrimRegistrationDetailsAndHashThePassword()
    {
        _users.CreateAsync("user@example.com", "Test User", Arg.Any<string>(), default).Returns(42);
        var service = new AuthService(_users, _sessions);

        int? userId = await service.RegisterAsync(
            " user@example.com ",
            "correct-password-123",
            " Test User ",
            default
        );

        Assert.Equal(42, userId);
        await _users
            .Received(1)
            .CreateAsync(
                "user@example.com",
                "Test User",
                Arg.Is<string>(hash => PasswordHasher.Verify("correct-password-123", hash)),
                default
            );
    }

    [Fact]
    public async Task ShouldReturnNullWhenRegistrationConflicts()
    {
        _users
            .CreateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), default)
            .Returns((int?)null);
        var service = new AuthService(_users, _sessions);

        Assert.Null(
            await service.RegisterAsync(
                "user@example.com",
                "correct-password-123",
                "Test User",
                default
            )
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectUnknownUsersAndIncorrectPasswords(bool userExists)
    {
        if (userExists)
        {
            _users
                .FindByEmailAsync("user@example.com", default)
                .Returns(
                    new User
                    {
                        Id = 42,
                        Email = "user@example.com",
                        FullName = "Test User",
                        PasswordHash = PasswordHasher.Hash("correct-password-123"),
                    }
                );
        }
        var service = new AuthService(_users, _sessions);

        Assert.Null(
            await service.AuthenticateAsync("user@example.com", "incorrect-password-123", default)
        );
        await _sessions
            .DidNotReceive()
            .CreateAsync(Arg.Any<int>(), Arg.Any<byte[]>(), Arg.Any<DateTime>(), default);
    }

    [Fact]
    public async Task ShouldCreateASessionAndStoreOnlyTheTokenHash()
    {
        var user = new User
        {
            Id = 42,
            Email = "user@example.com",
            FullName = "Test User",
            PasswordHash = PasswordHasher.Hash("correct-password-123"),
        };
        _users.FindByEmailAsync(user.Email, default).Returns(user);
        var service = new AuthService(_users, _sessions);
        var before = DateTime.UtcNow;

        var result = await service.AuthenticateAsync(
            " user@example.com ",
            "correct-password-123",
            default
        );

        Assert.NotNull(result);
        Assert.Same(user, result.User);
        Assert.Matches("^[0-9a-f]{64}$", result.Token);
        Assert.InRange(result.ExpiresAt, before.AddHours(24), DateTime.UtcNow.AddHours(24));
        byte[] expectedHash = SHA256.HashData(Convert.FromHexString(result.Token));
        await _sessions
            .Received(1)
            .CreateAsync(
                user.Id,
                Arg.Is<byte[]>(hash => hash.SequenceEqual(expectedHash)),
                result.ExpiresAt,
                default
            );
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("zz23456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public async Task ShouldRejectMalformedTokensWithoutLookingUpSessions(string token)
    {
        var service = new AuthService(_users, _sessions);

        var result = await service.FindSessionAsync(token, default);

        Assert.Null(result.Session);
        Assert.False(result.Renewed);
        await _sessions.DidNotReceive().FindByTokenHashAsync(Arg.Any<byte[]>(), default);
    }

    [Fact]
    public async Task ShouldRejectMissingSessions()
    {
        var service = new AuthService(_users, _sessions);
        byte[] expectedHash = SHA256.HashData(Convert.FromHexString(Token));

        var result = await service.FindSessionAsync(Token, default);

        Assert.Null(result.Session);
        Assert.False(result.Renewed);
        await _sessions
            .Received(1)
            .FindByTokenHashAsync(
                Arg.Is<byte[]>(hash => hash.SequenceEqual(expectedHash)),
                default
            );
    }

    [Theory]
    [InlineData(-1, -24, false)]
    [InlineData(20, -24, true)]
    [InlineData(20, -169, false)]
    public async Task ShouldRejectExpiredRevokedAndOverageSessions(
        int expiresInHours,
        int createdHoursAgo,
        bool revoked
    )
    {
        var now = DateTime.UtcNow;
        var session = new Session
        {
            Id = 1,
            CreatedAt = now.AddHours(createdHoursAgo),
            ExpiresAt = now.AddHours(expiresInHours),
            RevokedAt = revoked ? now.AddMinutes(-1) : null,
        };
        _sessions.FindByTokenHashAsync(Arg.Any<byte[]>(), default).Returns(session);
        var service = new AuthService(_users, _sessions);

        var result = await service.FindSessionAsync(Token, default);

        Assert.Null(result.Session);
        Assert.False(result.Renewed);
        await _sessions.DidNotReceive().RenewAsync(Arg.Any<int>(), Arg.Any<DateTime>(), default);
    }

    [Fact]
    public async Task ShouldKeepSessionsWithMoreThanTwelveHoursRemaining()
    {
        var now = DateTime.UtcNow;
        var session = new Session
        {
            Id = 1,
            CreatedAt = now.AddHours(-2),
            ExpiresAt = now.AddHours(22),
        };
        _sessions.FindByTokenHashAsync(Arg.Any<byte[]>(), default).Returns(session);
        var service = new AuthService(_users, _sessions);

        var result = await service.FindSessionAsync(Token, default);

        Assert.Same(session, result.Session);
        Assert.False(result.Renewed);
        await _sessions.DidNotReceive().RenewAsync(Arg.Any<int>(), Arg.Any<DateTime>(), default);
    }

    [Theory]
    [InlineData(-20, false)]
    [InlineData(-160, false)]
    [InlineData(-20, true)]
    public async Task ShouldRenewSessionsWithinTheSevenDayLimit(
        int createdHoursAgo,
        bool renewalRejected
    )
    {
        var now = DateTime.UtcNow;
        var session = new Session
        {
            Id = 1,
            CreatedAt = now.AddHours(createdHoursAgo),
            ExpiresAt = now.AddHours(4),
        };
        var renewed = renewalRejected ? null : new Session { Id = session.Id };
        _sessions.FindByTokenHashAsync(Arg.Any<byte[]>(), default).Returns(session);
        _sessions.RenewAsync(session.Id, Arg.Any<DateTime>(), default).Returns(renewed);
        var service = new AuthService(_users, _sessions);

        var result = await service.FindSessionAsync(Token, default);

        Assert.Same(renewed, result.Session);
        Assert.Equal(!renewalRejected, result.Renewed);
        var latestExpiry = session.CreatedAt.AddDays(7);
        await _sessions
            .Received(1)
            .RenewAsync(
                session.Id,
                Arg.Is<DateTime>(expiry =>
                    createdHoursAgo == -160
                        ? expiry == latestExpiry
                        : expiry >= now.AddHours(24) && expiry <= DateTime.UtcNow.AddHours(24)
                ),
                default
            );
    }

    [Fact]
    public async Task ShouldKeepSessionsAlreadyAtTheirMaximumLifetime()
    {
        var now = DateTime.UtcNow;
        var session = new Session
        {
            Id = 1,
            CreatedAt = now.AddHours(-160),
            ExpiresAt = now.AddHours(8),
        };
        _sessions.FindByTokenHashAsync(Arg.Any<byte[]>(), default).Returns(session);
        var service = new AuthService(_users, _sessions);

        var result = await service.FindSessionAsync(Token, default);

        Assert.Same(session, result.Session);
        Assert.False(result.Renewed);
        await _sessions.DidNotReceive().RenewAsync(Arg.Any<int>(), Arg.Any<DateTime>(), default);
    }

    [Fact]
    public async Task ShouldRevokeTheHashedTokenOnSignOut()
    {
        var service = new AuthService(_users, _sessions);
        byte[] expectedHash = SHA256.HashData(Convert.FromHexString(Token));

        await service.SignOutAsync(Token, default);

        await _sessions
            .Received(1)
            .RevokeAsync(Arg.Is<byte[]>(hash => hash.SequenceEqual(expectedHash)), default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task ShouldIgnoreMissingAndMalformedTokensOnSignOut(string? token)
    {
        var service = new AuthService(_users, _sessions);

        await service.SignOutAsync(token, default);

        await _sessions.DidNotReceive().RevokeAsync(Arg.Any<byte[]>(), default);
    }

    [Fact]
    public async Task ShouldReturnNoUserWithoutASession()
    {
        var service = new AuthService(_users, _sessions);

        Assert.Null(await service.GetCurrentUserAsync(null, default));
        await _users.DidNotReceive().FindByIdAsync(Arg.Any<int>(), default);
    }

    [Fact]
    public async Task ShouldResolveTheSessionUserAndForwardCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var user = new User
        {
            Id = 42,
            Email = "user@example.com",
            FullName = "Test User",
        };
        _users.FindByIdAsync(user.Id, cancellation.Token).Returns(user);
        var service = new AuthService(_users, _sessions);

        Assert.Same(
            user,
            await service.GetCurrentUserAsync(new Session { UserId = user.Id }, cancellation.Token)
        );
    }
}
