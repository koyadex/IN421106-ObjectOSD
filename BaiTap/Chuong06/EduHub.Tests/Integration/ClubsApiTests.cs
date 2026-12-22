using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EduHub.Tests.Integration;

/// <summary>
/// Không đặt connection string -> API dùng EF Core in-memory, không cần PostgreSQL.
/// Secret JWT truyền qua UseSetting; dữ liệu mẫu (admin, member) do DbSeeder tạo khi khởi động.
/// Đăng nhập một lần cho cả lớp test (endpoint /api/auth/login bị rate limit 10 lần/phút).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string AdminToken { get; private set; } = "";
    public string MemberToken { get; private set; } = "";

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        => builder.UseSetting("JwtSettings:Secret", "chuoi-bi-mat-chi-dung-cho-test-it-nhat-32-ky-tu");

    public async Task InitializeAsync()
    {
        AdminToken = await LoginAsync("admin@eduhub.local", "Admin@123");
        MemberToken = await LoginAsync("member@eduhub.local", "Member@123");
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    private async Task<string> LoginAsync(string email, string password)
    {
        var res = await CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await res.Content.ReadFromJsonAsync<LoginBody>())!.AccessToken;
    }

    public HttpClient ClientWith(string? token)
    {
        var client = CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private record LoginBody(string AccessToken);
}

public class ClubsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task GetClubs_WithoutToken_Returns401()
    {
        var res = await factory.ClientWith(null).GetAsync("/api/clubs");

        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetClubs_WithToken_Returns200()
    {
        var res = await factory.ClientWith(factory.MemberToken).GetAsync("/api/clubs");

        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var clubs = await res.Content.ReadFromJsonAsync<List<ClubResponse>>();
        clubs.Should().NotBeNull();
        clubs.Should().NotBeEmpty();
    }

    [Fact]
    public async Task PostClub_AsMember_Returns403()
    {
        var res = await factory.ClientWith(factory.MemberToken)
            .PostAsJsonAsync("/api/clubs", new { name = "Unauthorized Club", description = "Should fail" });

        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PostClub_AsAdminWithValidBody_Returns201AndClub()
    {
        // Admin được phép tạo CLB mới và API phải trả về 201 kèm JSON của CLB vừa tạo
        var res = await factory.ClientWith(factory.AdminToken)
            .PostAsJsonAsync("/api/clubs", new { name = "AI Research Club", description = "Machine learning study group" });

        res.StatusCode.Should().Be(HttpStatusCode.Created);
        res.Headers.Location.Should().NotBeNull();

        var created = await res.Content.ReadFromJsonAsync<ClubResponse>();
        created.Should().NotBeNull();
        created!.Id.Should().NotBeEmpty();
        created.Name.Should().Be("AI Research Club");
        created.Description.Should().Be("Machine learning study group");
    }

    [Fact]
    public async Task GetClubById_WhenNotExists_Returns404()
    {
        var res = await factory.ClientWith(factory.MemberToken).GetAsync($"/api/clubs/{Guid.NewGuid()}");

        res.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private record ClubResponse(Guid Id, string Name, string Description);
}
