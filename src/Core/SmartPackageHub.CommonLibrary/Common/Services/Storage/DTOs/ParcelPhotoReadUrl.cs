using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Storage.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record ParcelPhotoReadUrl(Uri Url, DateTime ExpiresAtUtc);
}
