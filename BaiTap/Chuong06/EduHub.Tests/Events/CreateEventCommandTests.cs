using EduHub.Application.Events;
using EduHub.Domain.Entities;
using EduHub.Domain.Interfaces;
using FluentAssertions;
using Moq;

namespace EduHub.Tests.Events;

public class CreateEventCommandTests
{
    [Fact]
    public async Task CreateEvent_WithValidData_ReturnsEvent()
    {
        var club = Club.Create("Robotics Club", "Hardware lab");
        var startTime = new DateTime(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc);
        var eventsRepo = new Mock<IEventRepository>();
        var clubsRepo = new Mock<IClubRepository>();
        clubsRepo.Setup(r => r.GetByIdAsync(club.Id, It.IsAny<CancellationToken>())).ReturnsAsync(club);
        var handler = new CreateEventCommandHandler(eventsRepo.Object, clubsRepo.Object);

        var result = await handler.HandleAsync(new CreateEventCommand(club.Id, "Intro Workshop", 50, startTime));

        result.Name.Should().Be("Intro Workshop");
        result.ClubId.Should().Be(club.Id);
        result.Capacity.Should().Be(50);
        result.StartTime.Should().Be(startTime);
        eventsRepo.Verify(
            r => r.AddAsync(It.Is<Event>(e => e.Id == result.Id && e.Name == "Intro Workshop"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateEvent_WithNegativeCapacity_ThrowsException()
    {
        // Domain Event.Create phải chặn sức chứa không dương và không lưu dữ liệu lỗi
        var club = Club.Create("Robotics Club", "Hardware lab");
        var eventsRepo = new Mock<IEventRepository>();
        var clubsRepo = new Mock<IClubRepository>();
        clubsRepo.Setup(r => r.GetByIdAsync(club.Id, It.IsAny<CancellationToken>())).ReturnsAsync(club);
        var handler = new CreateEventCommandHandler(eventsRepo.Object, clubsRepo.Object);

        var act = () => handler.HandleAsync(new CreateEventCommand(club.Id, "Bad Event", -5, DateTime.UtcNow.AddDays(1)));

        await act.Should().ThrowAsync<ArgumentException>();
        eventsRepo.Verify(r => r.AddAsync(It.IsAny<Event>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateEvent_WhenClubNotFound_ThrowsKeyNotFound()
    {
        // Không tìm thấy CLB tương ứng thì handler ném KeyNotFoundException
        var missingClubId = Guid.NewGuid();
        var eventsRepo = new Mock<IEventRepository>();
        var clubsRepo = new Mock<IClubRepository>();
        clubsRepo.Setup(r => r.GetByIdAsync(missingClubId, It.IsAny<CancellationToken>())).ReturnsAsync((Club?)null);
        var handler = new CreateEventCommandHandler(eventsRepo.Object, clubsRepo.Object);

        var act = () => handler.HandleAsync(new CreateEventCommand(missingClubId, "Orphan Event", 20, DateTime.UtcNow.AddDays(1)));

        await act.Should().ThrowAsync<KeyNotFoundException>();
        eventsRepo.Verify(r => r.AddAsync(It.IsAny<Event>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
