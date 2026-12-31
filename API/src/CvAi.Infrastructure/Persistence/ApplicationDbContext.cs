using CvAi.Domain.Entities;
using CvAi.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CvAi.Infrastructure.Persistence;

public sealed class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PendingRegistration> PendingRegistrations
    => Set<PendingRegistration>();
    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
    public DbSet<OptimizationRun> OptimizationRuns => Set<OptimizationRun>();
    public DbSet<OptimizationRunJob> OptimizationRunJobs => Set<OptimizationRunJob>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.UserId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(x => x.TokenHash)
                .HasMaxLength(128)
                .IsRequired();

            entity.Property(x => x.DeviceId)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.DeviceName)
                .HasMaxLength(100);

            entity.Property(x => x.DeviceType)
                .HasMaxLength(50);

            entity.Property(x => x.ReplacedByTokenHash)
                .HasMaxLength(128);

            entity.HasIndex(x => new { x.UserId, x.DeviceId });

            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.UserId);
        });

        builder.Entity<PendingRegistration>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.FullName)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(x => x.Email)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(x => x.NormalizedEmail)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(x => x.PasswordHash)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(x => x.OtpHash)
                .HasMaxLength(128)
                .IsRequired();

            entity.HasIndex(x => x.NormalizedEmail)
                .IsUnique();

            entity.HasIndex(x => x.ExpiresAtUtc);
        });

        builder.Entity<PasswordReset>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.UserId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(x => x.Email)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(x => x.NormalizedEmail)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(x => x.CodeHash)
                .HasMaxLength(128)
                .IsRequired();

            // One active reset request per user; a new request replaces it.
            entity.HasIndex(x => x.UserId)
                .IsUnique();

            entity.HasIndex(x => x.NormalizedEmail);

            entity.HasIndex(x => x.ExpiresAtUtc);
        });

        builder.Entity<OptimizationRun>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.UserId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(x => x.SourceFileName)
                .HasMaxLength(260)
                .IsRequired();

            entity.Property(x => x.SourceFormat)
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(x => x.OptimizedKey)
                .HasMaxLength(512);

            entity.Property(x => x.OutputFormat)
                .HasMaxLength(32);

            entity.Property(x => x.OptimizationSummary)
                .HasMaxLength(8000);

            entity.Property(x => x.CritiqueHistory)
                .HasMaxLength(10000);

            entity.Property(x => x.ErrorMessage)
                .HasMaxLength(1000);

            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => x.Status);
        });

        builder.Entity<OptimizationRunJob>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.JobDescription)
                .IsRequired();

            entity.Property(x => x.InputKey)
                .HasMaxLength(512)
                .IsRequired();

            entity.Property(x => x.OutputKey)
                .HasMaxLength(512)
                .IsRequired();

            entity.HasIndex(x => x.RunId).IsUnique();

            entity.HasOne<OptimizationRun>()
                .WithMany()
                .HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}