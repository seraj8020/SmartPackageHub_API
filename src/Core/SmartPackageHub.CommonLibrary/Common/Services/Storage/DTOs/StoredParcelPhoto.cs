using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.Services.Storage.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed record StoredParcelPhoto(
        string ClientPhotoId,
        string StorageKey,
        string Sha256,
        string ContentType,
        long ByteSize);
}
