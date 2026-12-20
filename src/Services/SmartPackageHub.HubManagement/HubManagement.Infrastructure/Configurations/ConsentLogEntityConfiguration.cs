using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class ConsentLogEntityConfiguration : IEntityTypeConfiguration<ConsentLog>
    {
        public void Configure(EntityTypeBuilder<ConsentLog> builder)
        {
            builder.ToTable("ConsentLogs");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.ResidentId).IsRequired();
            builder.Property(e => e.UserId).IsRequired();
            builder.Property(e => e.SocietyId).IsRequired();
            builder.Property(e => e.AcceptedAtUtc).IsRequired();
            builder.Property(e => e.Channel).IsRequired().HasMaxLength(20);
            builder.Property(e => e.NoticeVersion).IsRequired().HasMaxLength(40);
            builder.Property(e => e.PolicyVersion).IsRequired().HasMaxLength(40);
            builder.Property(e => e.Action).IsRequired().HasMaxLength(20);
            builder.Property(e => e.CoreServiceAccepted).IsRequired();
            builder.Property(e => e.MarketingAccepted).IsRequired();
            builder.Property(e => e.AnalyticsAccepted).IsRequired();

            builder.HasIndex(e => new { e.ResidentId, e.AcceptedAtUtc });
            builder.HasIndex(e => e.UserId);

            builder.HasOne<Resident>()
                .WithMany()
                .HasForeignKey(e => e.ResidentId)
                .IsRequired();

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .IsRequired();

            builder.HasOne<Society>()
                .WithMany()
                .HasForeignKey(e => e.SocietyId)
                .IsRequired();
        }
    }
}
