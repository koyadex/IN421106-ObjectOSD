using EduHub.Application.Abstractions;
using EduHub.Application.Auth;
using EduHub.Tests.Support;
using Moq;
using Xunit;

namespace EduHub.Tests.Auth;

public class RefreshTokenTests
{
    private static (LoginCommandHandler Login, RefreshCommandHandler Refresh, InMemoryRefreshTokenStore Store, ManualClock Clock) CreateHarness()
    {
        var member = TestAccounts.Member();
        var accounts = new Mock<IAccountRepository>();
        accounts.Setup(a => a.FindByEmailAsync(member.Email, It.IsAny<CancellationToken>())).ReturnsAsync(member);
        accounts.Setup(a => a.FindByIdAsync(member.Id, It.IsAny<CancellationToken>())).ReturnsAsync(member);

        var hasher = new Mock<IPasswordHasher>();
        hasher.Setup(h => h.Verify(It.IsAny<string>(), member.PasswordHash)).Returns(true);

        var tokens = new Mock<ITokenService>();
        tokens.SetupGet(t => t.ExpiresInSeconds).Returns(3600);
        tokens.SetupGet(t => t.RefreshTokenDays).Returns(7);
        tokens.Setup(t => t.GenerateAccessToken(member)).Returns("jwt-token");

        var store = new InMemoryRefreshTokenStore();
        var clock = new ManualClock(new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero));

        return (
            new LoginCommandHandler(accounts.Object, hasher.Object, tokens.Object, store, clock),
            new RefreshCommandHandler(accounts.Object, tokens.Object, store, clock),
            store,
            clock);
    }

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsNewPairAndRevokesOld()
    {
        var (login, refresh, store, _) = CreateHarness();
        var initial = await login.HandleAsync(new LoginCommand("an@eduhub.local", "Member@123"));

        var rotated = await refresh.HandleAsync(new RefreshCommand(initial.RefreshToken));

        Assert.False(string.IsNullOrEmpty(rotated.AccessToken));
        Assert.NotEqual(initial.RefreshToken, rotated.RefreshToken);

        var oldToken = await store.FindByHashAsync(RefreshTokens.Hash(initial.RefreshToken));
        var newToken = await store.FindByHashAsync(RefreshTokens.Hash(rotated.RefreshToken));
        Assert.NotNull(oldToken);
        Assert.True(oldToken.IsRevoked);
        Assert.NotNull(newToken);
        Assert.False(newToken.IsRevoked);
    }

    [Fact]
    public async Task Refresh_ReusingOldToken_RevokesWholeSession()
    {
        var (login, refresh, store, _) = CreateHarness();
        var first = await login.HandleAsync(new LoginCommand("an@eduhub.local", "Member@123"));
        var second = await refresh.HandleAsync(new RefreshCommand(first.RefreshToken));

        // Dùng lại token cũ phải bị từ chối và kéo theo thu hồi luôn token mới
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => refresh.HandleAsync(new RefreshCommand(first.RefreshToken)));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => refresh.HandleAsync(new RefreshCommand(second.RefreshToken)));

        Assert.All(store.Tokens, token => Assert.True(token.IsRevoked));
    }

    [Fact]
    public async Task Refresh_AfterExpiry_IsRejected()
    {
        var (login, refresh, _, clock) = CreateHarness();
        var initial = await login.HandleAsync(new LoginCommand("an@eduhub.local", "Member@123"));

        clock.Advance(TimeSpan.FromDays(8));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => refresh.HandleAsync(new RefreshCommand(initial.RefreshToken)));
    }
}
