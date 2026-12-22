using EduHub.Application.CheckIns;
using EduHub.Infrastructure.Auth;
using EduHub.Tests.Support;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EduHub.Tests.CheckIns;

public class QrTokenServiceTests
{
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero));

    private QrTokenService CreateService()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["QrSettings:Secret"] = "test-qr-signing-secret-with-at-least-32-bytes"
            })
            .Build();

        return new QrTokenService(config, _clock);
    }

    [Fact]
    public void Validate_FreshToken_IsValidAndReturnsEventId()
    {
        var service = CreateService();
        var eventId = Guid.NewGuid();

        var qr = service.Generate(eventId);
        var result = service.Validate(qr.Payload, out var parsedEventId);

        Assert.Equal(QrValidation.Valid, result);
        Assert.Equal(eventId, parsedEventId);
    }

    [Fact]
    public void Validate_After15Minutes_IsExpired()
    {
        var service = CreateService();
        var qr = service.Generate(Guid.NewGuid());

        _clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

        var result = service.Validate(qr.Payload, out _);
        Assert.Equal(QrValidation.Expired, result);
    }

    [Fact]
    public void Validate_TamperedBody_IsInvalid()
    {
        var service = CreateService();
        var qr1 = service.Generate(Guid.NewGuid());
        var qr2 = service.Generate(Guid.NewGuid());

        // Ghép payload của QR thứ nhất với chữ ký của QR thứ hai để giả mạo nội dung
        var tampered = $"{qr1.Payload.Split('.')[0]}.{qr2.Payload.Split('.')[1]}";

        Assert.Equal(QrValidation.Invalid, service.Validate(tampered, out _));
        Assert.Equal(QrValidation.Invalid, service.Validate("not-a-valid-qr", out _));
    }
}
