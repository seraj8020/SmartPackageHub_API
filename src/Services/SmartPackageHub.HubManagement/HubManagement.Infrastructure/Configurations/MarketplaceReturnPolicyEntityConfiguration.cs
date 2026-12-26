using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class MarketplaceReturnPolicyEntityConfiguration
        : IEntityTypeConfiguration<MarketplaceReturnPolicy>
    {
        public void Configure(EntityTypeBuilder<MarketplaceReturnPolicy> builder)
        {
            builder.ToTable("MarketplaceReturnPolicies");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.SellerName).IsRequired().HasMaxLength(100);
            builder.Property(e => e.Category).HasMaxLength(100);
            builder.Property(e => e.ReturnWindowDays)
                .IsRequired()
                .HasDefaultValue(MarketplaceReturnPolicy.DefaultReturnWindowDays);
            builder.Property(e => e.IsNonReturnable)
                .IsRequired()
                .HasDefaultValue(false);
            builder.Property(e => e.Notes).HasMaxLength(240);
            builder.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);
            builder.Property(e => e.CreatedAtUtc).IsRequired();
            builder.Property(e => e.UpdatedAtUtc).IsRequired();

            builder.HasIndex(e => new { e.SellerName, e.Category })
                .HasDatabaseName("IX_MarketplaceReturnPolicies_SellerName_Category");
        }
    }
}
