using EduHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Infrastructure.Persistence;

public class EduHubDbContext(DbContextOptions<EduHubDbContext> options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Member>(b =>
        {
            b.ToTable("members");
            b.Property(m => m.StudentId).HasMaxLength(20).IsRequired();
            b.HasIndex(m => m.StudentId).IsUnique();
            b.Property(m => m.FullName).HasMaxLength(150).IsRequired();
            b.Property(m => m.Email).HasMaxLength(200).IsRequired();
            b.HasIndex(m => m.Email).IsUnique();
        });

        modelBuilder.Entity<Club>(b =>
        {
            b.ToTable("clubs");
            b.Property(c => c.Name).HasMaxLength(150).IsRequired();
            b.Property(c => c.Description).HasMaxLength(1000);
        });

        modelBuilder.Entity<Event>(b =>
        {
            b.ToTable("events");
            b.Property(e => e.Name).HasMaxLength(200).IsRequired();
            b.Property(e => e.Capacity).HasDefaultValue(100);
            b.HasOne<Club>()
                .WithMany()
                .HasForeignKey(e => e.ClubId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Registration>(b =>
        {
            b.ToTable("registrations");
            b.Property(r => r.Status).HasMaxLength(20).IsRequired();
            b.HasOne<Member>()
                .WithMany()
                .HasForeignKey(r => r.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Event>()
                .WithMany()
                .HasForeignKey(r => r.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(r => new { r.MemberId, r.EventId }).IsUnique();
        });
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await Clubs.AnyAsync(ct)) return;

        var techClub = Club.Create("Tech Club", "CLB Công nghệ thông tin");
        var mediaClub = Club.Create("Media Club", "CLB Truyền thông và Thiết kế");
        var englishClub = Club.Create("English Club", "CLB Tiếng Anh giao tiếp");
        Clubs.AddRange(techClub, mediaClub, englishClub);

        var hackathon = Event.Create(
            "Hackathon nhỏ",
            techClub.Id,
            DateTime.UtcNow.AddDays(7),
            capacity: 2,
            description: "Demo giới hạn 2 chỗ",
            location: "Phòng A101");
        var workshop = Event.Create(
            "Workshop .NET 10",
            techClub.Id,
            DateTime.UtcNow.AddDays(14),
            capacity: 50,
            description: "Thực hành EF Core và Clean Architecture",
            location: "Hội trường B");
        Events.AddRange(hackathon, workshop);

        Members.AddRange(
            Member.Create("SV001", "Nguyễn Văn A", "sv001@eduhub.local"),
            Member.Create("SV002", "Trần Thị B", "sv002@eduhub.local"),
            Member.Create("SV003", "Lê Văn C", "sv003@eduhub.local"));

        await SaveChangesAsync(ct);
    }
}
