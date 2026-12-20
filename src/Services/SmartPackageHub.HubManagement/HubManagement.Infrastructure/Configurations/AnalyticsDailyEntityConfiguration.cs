using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class AnalyticsDailyEntityConfiguration : IEntityTypeConfiguration<AnalyticsDaily>
    {
        public void Configure(EntityTypeBuilder<AnalyticsDaily> builder)
        {
            builder.ToTable("AnalyticsDailies");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.SocietyId).IsRequired();
            builder.Property(e => e.Day).IsRequired();
            builder.Property(p => p.PackagesReceived).IsRequired();
            builder.Property(p => p.PackagesDelivered).IsRequired();
            builder.Property(p => p.OverdueCount).IsRequired();
            builder.Property(p => p.PendingCountVersion).IsRequired().HasDefaultValue(0);
            builder.Property(p => p.CourierSplitJson).IsRequired().HasDefaultValue("{}");
            builder.Property(p => p.LastRolledUpAtUtc);

            builder.HasIndex(e => e.SocietyId);
            builder.HasIndex(e => new { e.SocietyId, e.Day })
                .IsUnique()
                .HasDatabaseName("IX_AnalyticsDailies_SocietyId_Day");

            builder.HasOne<Society>()
                .WithMany()
                .HasForeignKey(e => e.SocietyId)
                .IsRequired();
        }
    }
}
