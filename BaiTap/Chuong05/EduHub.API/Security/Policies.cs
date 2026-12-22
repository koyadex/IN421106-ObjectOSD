using EduHub.Domain.Entities;
using Microsoft.AspNetCore.Authorization;

namespace EduHub.API.Security;

/// <summary>Tên các Authorization Policy và cách định nghĩa chúng.</summary>
public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string CanIssueQr = "CanIssueQr";

    public static void Configure(AuthorizationOptions options)
    {
        // Chỉ người có role Admin mới được phép thực hiện thao tác quản trị
        options.AddPolicy(AdminOnly, p => p.RequireRole(Roles.Admin));

        // Admin hoặc người được cấp claim permission = qr.issue mới được phát hành mã QR
        options.AddPolicy(CanIssueQr, p => p.RequireAssertion(ctx =>
            ctx.User.IsInRole(Roles.Admin) ||
            ctx.User.HasClaim(AppClaims.Permission, AppClaims.QrIssue)));
    }
}
