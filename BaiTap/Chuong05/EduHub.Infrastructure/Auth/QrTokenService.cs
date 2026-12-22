using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduHub.Application.CheckIns;
using Microsoft.Extensions.Configuration;

namespace EduHub.Infrastructure.Auth;

/// <summary>
/// Payload QR = base64url(json{eventId, issuedAt}) + "." + base64url(HMAC-SHA256).
/// Sống 15 phút. Ký bằng QrSettings:Secret (nếu không có thì dùng JwtSettings:Secret).
/// </summary>
public class QrTokenService(IConfiguration config, TimeProvider clock) : IQrTokenService
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record QrData(Guid EventId, long IssuedAt);

    public QrPayload Generate(Guid eventId)
    {
        var issued = clock.GetUtcNow();
        var json = JsonSerializer.SerializeToUtf8Bytes(new QrData(eventId, issued.ToUnixTimeSeconds()), JsonOptions);
        var body = Base64UrlEncode(json);
        var signature = ComputeSignature(body);
        return new QrPayload($"{body}.{Base64UrlEncode(signature)}", issued.UtcDateTime.Add(Lifetime));
    }

    public QrValidation Validate(string payload, out Guid eventId)
    {
        eventId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(payload))
            return QrValidation.Invalid;

        var parts = payload.Split('.');
        if (parts.Length != 2)
            return QrValidation.Invalid;

        byte[] providedSignature;
        try
        {
            providedSignature = Base64UrlDecode(parts[1]);
        }
        catch (FormatException)
        {
            return QrValidation.Invalid;
        }

        // Bắt buộc kiểm tra chữ ký HMAC bằng FixedTimeEquals TRƯỚC khi phân tích JSON hoặc xét hạn
        var expectedSignature = ComputeSignature(parts[0]);
        if (!CryptographicOperations.FixedTimeEquals(providedSignature, expectedSignature))
            return QrValidation.Invalid;

        try
        {
            var bodyBytes = Base64UrlDecode(parts[0]);
            var data = JsonSerializer.Deserialize<QrData>(bodyBytes, JsonOptions);
            if (data is null || data.EventId == Guid.Empty)
                return QrValidation.Invalid;

            var issuedAt = DateTimeOffset.FromUnixTimeSeconds(data.IssuedAt);
            if (clock.GetUtcNow() - issuedAt > Lifetime)
                return QrValidation.Expired;

            eventId = data.EventId;
            return QrValidation.Valid;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentOutOfRangeException)
        {
            // Payload bị hỏng không được làm sập API
            return QrValidation.Invalid;
        }
    }

    private byte[] ComputeSignature(string body) =>
        HMACSHA256.HashData(GetSecretBytes(), Encoding.UTF8.GetBytes(body));

    private byte[] GetSecretBytes()
    {
        var secret = config["QrSettings:Secret"];
        if (string.IsNullOrEmpty(secret))
            secret = config["JwtSettings:Secret"];

        if (string.IsNullOrEmpty(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException(
                "QrSettings:Secret (or fallback JwtSettings:Secret) must be at least 32 UTF-8 bytes.");

        return Encoding.UTF8.GetBytes(secret);
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] Base64UrlDecode(string input)
    {
        var base64 = input.Replace('-', '+').Replace('_', '/');
        base64 += (base64.Length % 4) switch
        {
            0 => "",
            2 => "==",
            3 => "=",
            _ => throw new FormatException("Invalid base64url length.")
        };
        return Convert.FromBase64String(base64);
    }
}
