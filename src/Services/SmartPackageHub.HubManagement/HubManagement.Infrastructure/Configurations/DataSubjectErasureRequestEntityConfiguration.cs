using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class DataSubjectErasureRequestEntityConfiguration
        : IEntityTypeConfiguration<DataSubjectErasureRequest>
    {
        public void Configure(EntityTypeBuilder<DataSubjectErasureRequest> builder)
        {
            builder.ToTable("DataSubjectErasureRequests");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.ResidentId).IsRequired();
            builder.Property(e => e.SocietyId).IsRequired();
            builder.Property(e => e.Status).IsRequired().HasMaxLength(40);
            builder.Property(e => e.Origin).IsRequired().HasMaxLength(40);
            builder.Property(e => e.RequiresSocietyApproval).IsRequired();
            builder.Property(e => e.ApprovalReasonCode).IsRequired().HasMaxLength(80);
            builder.Property(e => e.RequestedAtUtc).IsRequired();
            builder.Property(e => e.ConfirmedAtUtc);
            builder.Property(e => e.SlaPausedAtUtc);
            builder.Property(e => e.SlaResumedAtUtc);
            builder.Property(e => e.DecidedByUserId);
            builder.Property(e => e.DecidedAtUtc);
            builder.Property(e => e.DecisionNote).HasMaxLength(1000);
            builder.Property(e => e.CompletedAtUtc);

            builder.Ignore(e => e.IsSlaPaused);

            builder.HasIndex(e => new { e.ResidentId, e.RequestedAtUtc });
            builder.HasIndex(e => new { e.SocietyId, e.Status });

            builder.HasOne<Resident>()
                .WithMany()
                .HasForeignKey(e => e.ResidentId)
                .IsRequired();

            builder.HasOne<Society>()
                .WithMany()
                .HasForeignKey(e => e.SocietyId)
                .IsRequired();
        }
    }
}
