using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class SocietyDeliverySlotWindowEntityConfiguration
        : IEntityTypeConfiguration<SocietyDeliverySlotWindow>
    {
        public void Configure(EntityTypeBuilder<SocietyDeliverySlotWindow> builder)
        {
            builder.ToTable("SocietyDeliverySlotWindows");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.SocietyId).IsRequired();
            builder.Property(e => e.StartTime).IsRequired();
            builder.Property(e => e.EndTime).IsRequired();
            builder.Property(e => e.Label).IsRequired().HasMaxLength(40);
            builder.Property(e => e.Capacity).IsRequired().HasDefaultValue(SocietyDeliverySlotWindow.DefaultCapacity);
            builder.Property(e => e.IsDefault).IsRequired();
            builder.Property(e => e.SortOrder).IsRequired();
            builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);

            builder.HasOne<Society>()
                .WithMany()
                .HasForeignKey(e => e.SocietyId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(e => new { e.SocietyId, e.StartTime, e.EndTime })
                .IsUnique()
                .HasDatabaseName("UX_SocietyDeliverySlotWindows_SocietyId_Start_End");

            builder.HasIndex(e => new { e.SocietyId, e.SortOrder })
                .HasDatabaseName("IX_SocietyDeliverySlotWindows_SocietyId_SortOrder");
        }
    }
}
