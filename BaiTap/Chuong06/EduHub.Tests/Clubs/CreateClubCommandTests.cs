using System.ComponentModel.DataAnnotations;
using EduHub.Application.Clubs;
using EduHub.Domain.Entities;
using EduHub.Domain.Interfaces;
using FluentAssertions;
using Moq;

namespace EduHub.Tests.Clubs;

public class CreateClubCommandTests
{
    [Fact]
    public async Task CreateClub_WithValidName_SavesAndReturnsClub()
    {
        // Chuẩn bị mock repository và handler tạo CLB hợp lệ
        var mockRepo = new Mock<IClubRepository>();
        var handler = new CreateClubCommandHandler(mockRepo.Object);

        var result = await handler.HandleAsync(new CreateClubCommand("Coding Club", "Weekly practice"));

        result.Name.Should().Be("Coding Club");
        result.Description.Should().Be("Weekly practice");
        mockRepo.Verify(
            r => r.AddAsync(
                It.Is<Club>(c => c.Name == "Coding Club" && c.Description == "Weekly practice"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateClub_WhenNameEmpty_ThrowsValidationException(string invalidName)
    {
        // Tên rỗng hoặc chỉ toàn khoảng trắng phải bị từ chối trước khi ghi xuống DB
        var mockRepo = new Mock<IClubRepository>();
        var handler = new CreateClubCommandHandler(mockRepo.Object);

        var act = () => handler.HandleAsync(new CreateClubCommand(invalidName, "Desc"));

        await act.Should().ThrowAsync<ValidationException>();
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Club>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
