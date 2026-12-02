using EduHub.Application.Common;
using EduHub.Application.Registrations;
using EduHub.Domain.Abstractions;
using EduHub.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EduHub.Tests.Registrations;

public class RegisterForEventTests
{
    private readonly Mock<IEventRepository> _events = new();
    private readonly Mock<IRegistrationRepository> _registrations = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    private RegisterForEventCommandHandler CreateHandler() => new(
        _events.Object, _registrations.Object, _uow.Object, NullLogger<RegisterForEventCommandHandler>.Instance);

    [Fact]
    public async Task Register_Valid_AddsAndSavesOnce()
    {
        var ev = Event.Create("Workshop", Guid.NewGuid(), DateTime.UtcNow.AddDays(1), 10);
        var memberId = Guid.NewGuid();
        _events.Setup(x => x.GetByIdAsync(ev.Id, default)).ReturnsAsync(ev);
        _registrations.Setup(x => x.MemberExistsAsync(memberId, default)).ReturnsAsync(true);
        _registrations.Setup(x => x.ExistsAsync(memberId, ev.Id, default)).ReturnsAsync(false);
        _registrations.Setup(x => x.CountActiveByEventIdAsync(ev.Id, default)).ReturnsAsync(0);

        var result = await CreateHandler().HandleAsync(new RegisterForEventCommand(memberId, ev.Id));

        Assert.Equal(ev.Id, result.EventId);
        Assert.Equal(memberId, result.MemberId);
        _registrations.Verify(x => x.Add(It.IsAny<Registration>()), Times.Once);
        _uow.Verify(x => x.SaveChangesAsync(default), Times.Once);
    }

    [Fact]
    public async Task Register_UnknownEvent_ThrowsNotFound()
    {
        _events.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), default)).ReturnsAsync((Event?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateHandler().HandleAsync(new RegisterForEventCommand(Guid.NewGuid(), Guid.NewGuid())));
        _uow.Verify(x => x.SaveChangesAsync(default), Times.Never);
    }

    [Fact]
    public async Task Register_Duplicate_ThrowsConflict()
    {
        var ev = Event.Create("Workshop", Guid.NewGuid(), DateTime.UtcNow.AddDays(1), 10);
        var memberId = Guid.NewGuid();
        _events.Setup(x => x.GetByIdAsync(ev.Id, default)).ReturnsAsync(ev);
        _registrations.Setup(x => x.MemberExistsAsync(memberId, default)).ReturnsAsync(true);
        _registrations.Setup(x => x.ExistsAsync(memberId, ev.Id, default)).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() =>
            CreateHandler().HandleAsync(new RegisterForEventCommand(memberId, ev.Id)));
        _uow.Verify(x => x.SaveChangesAsync(default), Times.Never);
    }

    [Fact]
    public async Task Register_WhenFull_ThrowsBusinessRule()
    {
        var ev = Event.Create("Workshop", Guid.NewGuid(), DateTime.UtcNow.AddDays(1), 2);
        var memberId = Guid.NewGuid();
        _events.Setup(x => x.GetByIdAsync(ev.Id, default)).ReturnsAsync(ev);
        _registrations.Setup(x => x.MemberExistsAsync(memberId, default)).ReturnsAsync(true);
        _registrations.Setup(x => x.ExistsAsync(memberId, ev.Id, default)).ReturnsAsync(false);
        _registrations.Setup(x => x.CountActiveByEventIdAsync(ev.Id, default)).ReturnsAsync(2);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            CreateHandler().HandleAsync(new RegisterForEventCommand(memberId, ev.Id)));
        _uow.Verify(x => x.SaveChangesAsync(default), Times.Never);
    }
}
