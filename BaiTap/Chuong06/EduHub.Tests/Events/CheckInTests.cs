using EduHub.Domain.Entities;
using FluentAssertions;

namespace EduHub.Tests.Events;

public class CheckInTests
{
    [Fact]
    public void Verify_FirstTime_SetsIsVerifiedTrue()
    {
        // Lần điểm danh đầu tiên phải đánh dấu xác thực và lưu đúng thời điểm UTC
        var checkIn = CheckIn.CreateForRegistration(Guid.NewGuid());
        var utcNow = new DateTime(2026, 12, 22, 13, 30, 0, DateTimeKind.Utc);

        checkIn.Verify(utcNow);

        checkIn.IsVerified.Should().BeTrue();
        checkIn.CheckedInAt.Should().Be(utcNow);
    }

    [Fact]
    public void Verify_SecondTime_ThrowsInvalidOperation()
    {
        // Không cho phép xác thực điểm danh lặp lại trên cùng một lượt đăng ký
        var checkIn = CheckIn.CreateForRegistration(Guid.NewGuid());
        var firstTime = new DateTime(2026, 12, 22, 13, 30, 0, DateTimeKind.Utc);
        checkIn.Verify(firstTime);

        var act = () => checkIn.Verify(firstTime.AddMinutes(5));

        act.Should().Throw<InvalidOperationException>();
        checkIn.CheckedInAt.Should().Be(firstTime);
    }
}
