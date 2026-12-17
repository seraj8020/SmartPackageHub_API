using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations;

internal sealed class ResidentErasureRequestEntityConfiguration : IEntityTypeConfiguration<ResidentErasureRequest>
{
    public void Configure(EntityTypeBuilder<ResidentErasureRequest> builder)
    {
        builder.ToTable("ResidentErasureRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasMaxLength(40).IsRequired();
        builder.Property(x => x.ExemptionReason).HasMaxLength(100);
        builder.Property(x => x.DecisionReason).HasMaxLength(1000);
        builder.HasIndex(x => new { x.SocietyId, x.Status, x.RequestedAtUtc });
        builder.HasIndex(x => new { x.ResidentId, x.RequestedAtUtc });
        builder.HasIndex(x => new { x.Status, x.RetentionEndsAtUtc });
        builder.HasOne<Resident>().WithMany().HasForeignKey(x => x.ResidentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Society>().WithMany().HasForeignKey(x => x.SocietyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SupportRequest>().WithMany().HasForeignKey(x => x.SupportRequestId).OnDelete(DeleteBehavior.SetNull);
    }
}
