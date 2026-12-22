using EduHub.Application.Abstractions;

namespace EduHub.Application.Auth;

public record RefreshCommand(string RefreshToken);

/// <summary>Đổi refresh token lấy cặp token mới (xoay vòng) hoặc đăng xuất (thu hồi).</summary>
public class RefreshCommandHandler(
    IAccountRepository accounts,
    ITokenService tokens,
    IRefreshTokenStore store,
    TimeProvider clock)
{
    public async Task<LoginResult> HandleAsync(RefreshCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
            throw new UnauthorizedAccessException("Invalid or expired refresh token.");

        var hash = RefreshTokens.Hash(command.RefreshToken);
        var stored = await store.FindByHashAsync(hash, ct);
        if (stored is null)
            throw new UnauthorizedAccessException("Invalid or expired refresh token.");

        var now = clock.GetUtcNow().UtcDateTime;

        // Phát hiện tái sử dụng refresh token đã thu hồi: thu hồi toàn bộ phiên của người dùng
        if (stored.IsRevoked)
        {
            await store.RevokeAllAsync(stored.UserId, now, ct);
            await store.SaveChangesAsync(ct);
            throw new UnauthorizedAccessException("Refresh token reuse detected. Please sign in again.");
        }

        if (stored.IsExpired(now))
            throw new UnauthorizedAccessException("Invalid or expired refresh token.");

        var account = await accounts.FindByIdAsync(stored.UserId, ct);
        if (account is null)
        {
            stored.Revoke(now);
            await store.SaveChangesAsync(ct);
            throw new UnauthorizedAccessException("Invalid or expired refresh token.");
        }

        // Xoay vòng token: thu hồi token cũ và phát cặp mới trong cùng một lần lưu
        stored.Revoke(now);
        return await LoginCommandHandler.IssueAsync(account, tokens, store, clock, ct);
    }

    public async Task LogoutAsync(RefreshCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
            return;

        // Đăng xuất có tính luỹ đẳng (idempotent): token không tồn tại cũng không báo lỗi
        var stored = await store.FindByHashAsync(RefreshTokens.Hash(command.RefreshToken), ct);
        if (stored is null)
            return;

        stored.Revoke(clock.GetUtcNow().UtcDateTime);
        await store.SaveChangesAsync(ct);
    }
}
