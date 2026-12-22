using EduHub.Application.Registrations;
using EduHub.Domain.Entities;
using EduHub.Domain.Interfaces;
using FluentAssertions;
using Moq;

namespace EduHub.Tests.Registrations;

public class RegisterForEventTests
{
    [Fact]
    public async Task Register_WhenEventNotFull_CreatesRegistration()
    {
        // Khi sự kiện còn chỗ và thành viên chưa đăng ký thì tạo đăng ký đã xác nhận
        var ev = Event.Create("Hackathon", Guid.NewGuid(), DateTime.UtcNow.AddDays(5), 10);
        var memberId = Guid.NewGuid();
        var eventsRepo = new Mock<IEventRepository>();
        var registrationsRepo = new Mock<IRegistrationRepository>();
        eventsRepo.Setup(r => r.GetByIdAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ev);
        registrationsRepo.Setup(r => r.ExistsAsync(ev.Id, memberId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        registrationsRepo.Setup(r => r.CountByEventAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(4);
        var handler = new RegisterForEventCommandHandler(eventsRepo.Object, registrationsRepo.Object);

        var result = await handler.HandleAsync(new RegisterForEventCommand(ev.Id, memberId));

        result.EventId.Should().Be(ev.Id);
        result.MemberId.Should().Be(memberId);
        result.Status.Should().Be("Confirmed");
        registrationsRepo.Verify(
            r => r.AddAsync(It.Is<Registration>(reg => reg.EventId == ev.Id && reg.MemberId == memberId), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Register_WhenEventFull_ThrowsException()
    {
        // Khi số lượt đăng ký đã chạm giới hạn Capacity thì từ chối đăng ký mới
        var ev = Event.Create("Full Workshop", Guid.NewGuid(), DateTime.UtcNow.AddDays(5), 2);
        var memberId = Guid.NewGuid();
        var eventsRepo = new Mock<IEventRepository>();
        var registrationsRepo = new Mock<IRegistrationRepository>();
        eventsRepo.Setup(r => r.GetByIdAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ev);
        registrationsRepo.Setup(r => r.ExistsAsync(ev.Id, memberId, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        registrationsRepo.Setup(r => r.CountByEventAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(2);
        var handler = new RegisterForEventCommandHandler(eventsRepo.Object, registrationsRepo.Object);

        var act = () => handler.HandleAsync(new RegisterForEventCommand(ev.Id, memberId));

        await act.Should().ThrowAsync<InvalidOperationException>();
        registrationsRepo.Verify(r => r.AddAsync(It.IsAny<Registration>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Register_Duplicate_ThrowsException()
    {
        // Không cho phép cùng một thành viên đăng ký trùng vào một sự kiện
        var ev = Event.Create("Seminar", Guid.NewGuid(), DateTime.UtcNow.AddDays(5), 30);
        var memberId = Guid.NewGuid();
        var eventsRepo = new Mock<IEventRepository>();
        var registrationsRepo = new Mock<IRegistrationRepository>();
        eventsRepo.Setup(r => r.GetByIdAsync(ev.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ev);
        registrationsRepo.Setup(r => r.ExistsAsync(ev.Id, memberId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new RegisterForEventCommandHandler(eventsRepo.Object, registrationsRepo.Object);

        var act = () => handler.HandleAsync(new RegisterForEventCommand(ev.Id, memberId));

        await act.Should().ThrowAsync<InvalidOperationException>();
        registrationsRepo.Verify(r => r.AddAsync(It.IsAny<Registration>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
