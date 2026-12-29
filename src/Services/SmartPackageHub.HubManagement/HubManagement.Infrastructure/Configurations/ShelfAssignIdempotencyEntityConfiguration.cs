using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class ShelfAssignIdempotencyEntityConfiguration : IEntityTypeConfiguration<ShelfAssignIdempotency>
    {
        public void Configure(EntityTypeBuilder<ShelfAssignIdempotency> builder)
        {
            builder.ToTable("ShelfAssignIdempotency");
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Key).IsRequired().HasMaxLength(128);
            builder.Property(e => e.PackageId).IsRequired();
            builder.Property(e => e.ResponseJson).IsRequired().HasColumnType("text");
            builder.Property(e => e.CreatedAtUtc).IsRequired();
            builder.HasIndex(e => e.Key)
                .IsUnique()
                .HasDatabaseName("IX_ShelfAssignIdempotency_Key");
        }
    }
}
