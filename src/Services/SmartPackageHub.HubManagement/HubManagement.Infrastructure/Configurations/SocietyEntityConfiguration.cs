using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class SocietyEntityConfiguration : IEntityTypeConfiguration<Society>
    {
        public void Configure(EntityTypeBuilder<Society> builder)
        {
            builder.ToTable("Societies");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
            builder.Property(e => e.OnboardedAtUtc)
                .HasDefaultValueSql("(now() AT TIME ZONE 'utc')");
            builder.Property(e => e.OffboardedAtUtc);
            builder.Property(e => e.OffboardCoolOffDays).IsRequired().HasDefaultValue(60);
            builder.Property(e => e.ExportPackId);
            builder.Property(e => e.ExportGeneratedAtUtc);
            builder.Property(e => e.CoolOffStartedAtUtc);
            builder.Property(e => e.CoolOffEndsAtUtc);
            builder.Property(e => e.CoolOffStartedByUserId);
            builder.Property(e => e.WipedAtUtc);
            builder.Property(e => e.WipedByUserId);
            builder.Ignore(e => e.IsLive);
            builder.Ignore(e => e.IsAccessBlocked);
            builder.Ignore(e => e.OffboardPhase);
            builder.Property(p => p.ContactEmail).HasMaxLength(150);
            builder.Property(p => p.Phone).HasMaxLength(50);
            builder.Property(e => e.OverdueAfterHours).IsRequired().HasDefaultValue(24);
            builder.Property(e => e.CollectionReminderLocalTime).IsRequired().HasDefaultValue(new TimeOnly(10, 0));
            builder.Property(e => e.TimeZoneId).IsRequired().HasMaxLength(100).HasDefaultValue("Asia/Kolkata");
            builder.Property(e => e.DeliveredPackageRetentionMonths).IsRequired().HasDefaultValue(24);
            builder.Property(e => e.DeliveredPackagePostRetentionAction)
                .IsRequired()
                .HasMaxLength(40)
                .HasDefaultValue("Anonymise");

            builder.OwnsOne(e => e.Address, addrBuilder =>
            {
                addrBuilder.Property(a => a.Street).HasColumnName("Street").IsRequired().HasMaxLength(200);
                addrBuilder.Property(a => a.City).HasColumnName("City").IsRequired().HasMaxLength(100);
                addrBuilder.Property(a => a.State).HasColumnName("State").IsRequired().HasMaxLength(100);
                addrBuilder.Property(a => a.ZipCode).HasColumnName("ZipCode").IsRequired().HasMaxLength(20);
                addrBuilder.Property(a => a.Country).HasColumnName("Country").IsRequired().HasMaxLength(100);
            });
        }
    }
}
