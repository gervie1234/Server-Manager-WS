using AspStudio.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AspStudio.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<MonitoringSetting> MonitoringSettings => Set<MonitoringSetting>();

        public DbSet<PerformanceHistory> PerformanceHistories => Set<PerformanceHistory>();

        public DbSet<DiagnosticSnapshot> DiagnosticSnapshots => Set<DiagnosticSnapshot>();

        public DbSet<AlertRecord> AlertRecords => Set<AlertRecord>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<MonitoringSetting>(entity =>
            {
                entity.ToTable("MonitoringSettings");
                entity.Property(e => e.TelegramBotToken).HasMaxLength(512);
                entity.Property(e => e.TelegramChatId).HasMaxLength(128);
                entity.Property(e => e.WatchedServices).HasColumnType("longtext");
            });

            builder.Entity<PerformanceHistory>(entity =>
            {
                entity.ToTable("PerformanceHistories");
                entity.HasIndex(e => e.CapturedAtUtc);
                entity.Property(e => e.CpuUsagePercent).HasPrecision(5, 2);
                entity.Property(e => e.MemoryUsagePercent).HasPrecision(5, 2);
                entity.Property(e => e.DiskUsagePercent).HasPrecision(5, 2);
                entity.Property(e => e.TopCpuProcessesJson).HasColumnType("longtext");
            });

            builder.Entity<DiagnosticSnapshot>(entity =>
            {
                entity.ToTable("DiagnosticSnapshots");
                entity.HasIndex(e => e.CapturedAtUtc);
                entity.Property(e => e.AlertKey).HasMaxLength(128);
                entity.Property(e => e.AlertMessage).HasMaxLength(1024);
                entity.Property(e => e.CpuUsagePercent).HasPrecision(5, 2);
                entity.Property(e => e.MemoryUsagePercent).HasPrecision(5, 2);
                entity.Property(e => e.DiskUsagePercent).HasPrecision(5, 2);
                entity.Property(e => e.TopCpuProcessesJson).HasColumnType("longtext");
                entity.Property(e => e.TopMemoryProcessesJson).HasColumnType("longtext");
                entity.Property(e => e.RunningServicesJson).HasColumnType("longtext");
                entity.Property(e => e.IisStatusJson).HasColumnType("longtext");
                entity.Property(e => e.RecentEventLogsJson).HasColumnType("longtext");
            });

            builder.Entity<AlertRecord>(entity =>
            {
                entity.ToTable("AlertRecords");
                entity.HasIndex(e => e.AlertKey);
                entity.HasIndex(e => e.IsActive);
                entity.HasIndex(e => e.IsRead);
                entity.HasOne(e => e.DiagnosticSnapshot)
                    .WithMany()
                    .HasForeignKey(e => e.DiagnosticSnapshotId)
                    .OnDelete(DeleteBehavior.SetNull);
                entity.Property(e => e.AlertKey).HasMaxLength(128);
                entity.Property(e => e.AlertType).HasMaxLength(64);
                entity.Property(e => e.Severity).HasMaxLength(32);
                entity.Property(e => e.Message).HasMaxLength(1024);
            });
        }
    }
}
