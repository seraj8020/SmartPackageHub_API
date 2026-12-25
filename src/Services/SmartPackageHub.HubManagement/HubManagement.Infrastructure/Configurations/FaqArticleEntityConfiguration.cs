using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.HubManagement.Infrastructure.Configurations
{
    [ExcludeFromCodeCoverage]
    internal sealed class FaqArticleEntityConfiguration : IEntityTypeConfiguration<FaqArticle>
    {
        public void Configure(EntityTypeBuilder<FaqArticle> builder)
        {
            builder.ToTable("FaqArticles");
            builder.HasKey(e => e.Id);

            builder.Property(e => e.Category).IsRequired().HasMaxLength(60);
            builder.Property(e => e.Question).IsRequired().HasMaxLength(240);
            builder.Property(e => e.Answer).IsRequired().HasMaxLength(4000);
            builder.Property(e => e.SortOrder).IsRequired();
            builder.Property(e => e.IsPublished).IsRequired().HasDefaultValue(true);
            builder.Property(e => e.CreatedAtUtc).IsRequired();
            builder.Property(e => e.UpdatedAtUtc).IsRequired();

            builder.HasIndex(e => new { e.IsPublished, e.Category, e.SortOrder })
                .HasDatabaseName("IX_FaqArticles_Published_Category_SortOrder");
        }
    }
}
