using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class DataSubjectRightsRequestEntityConfiguration
        : IEntityTypeConfiguration<DataSubjectRightsRequest>
    {
        public void Configure(EntityTypeBuilder<DataSubjectRightsRequest> builder)
        {
            builder.ToTable("DataSubjectRightsRequests");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.ResidentId).IsRequired();
            builder.Property(e => e.SocietyId).IsRequired();
            builder.Property(e => e.RequestType).IsRequired().HasMaxLength(40);
            builder.Property(e => e.Status).IsRequired().HasMaxLength(40);
            builder.Property(e => e.Detail).HasMaxLength(2000);
            builder.Property(e => e.RequestPayloadJson).HasMaxLength(8000);
            builder.Property(e => e.RequestedAtUtc).IsRequired();
            builder.Property(e => e.AcknowledgeDueAtUtc);
            builder.Property(e => e.AcknowledgedAtUtc);
            builder.Property(e => e.StartedAtUtc);
            builder.Property(e => e.CompletedAtUtc);
            builder.Property(e => e.SlaDueAtUtc).IsRequired();
            builder.Property(e => e.SlaPausedAtUtc);
            builder.Property(e => e.SlaResumedAtUtc);
            builder.Property(e => e.SlaPausedTotalMinutes).IsRequired();
            builder.Property(e => e.DecidedByUserId);
            builder.Property(e => e.DecidedAtUtc);
            builder.Property(e => e.DecisionNote).HasMaxLength(1000);
            builder.Property(e => e.Outcome).HasMaxLength(40);
            builder.Property(e => e.AdminNotes).HasMaxLength(4000);
            builder.Property(e => e.LinkedErasureRequestId);
            builder.Property(e => e.AccessExportJson).HasColumnType("text");
            builder.Property(e => e.AccessExportGeneratedAtUtc);

            builder.Ignore(e => e.IsOpenLike);
            builder.Ignore(e => e.IsSlaPaused);
            builder.Ignore(e => e.IsAcknowledged);

            builder.HasIndex(e => new { e.ResidentId, e.RequestedAtUtc });
            builder.HasIndex(e => new { e.SocietyId, e.Status });
            builder.HasIndex(e => new { e.SocietyId, e.RequestType, e.Status });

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
