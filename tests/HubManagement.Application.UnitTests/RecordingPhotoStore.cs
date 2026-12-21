using SmartPackageHub.Common.Services.Storage.Abstractions;
using SmartPackageHub.Common.Services.Storage.DTOs;

namespace HubManagement.Application.UnitTests;

internal sealed class RecordingPhotoStore : IParcelPhotoStore
{
    public List<string> Deleted { get; } = [];

    public bool ThrowOnDelete { get; set; }

    public Task<StoredParcelPhoto> SaveAsync(string clientPhotoId, ReadOnlyMemory<byte> bytes, string contentType, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<StoredParcelPhoto?> FindAsync(string clientPhotoId, CancellationToken cancellationToken = default) =>
        Task.FromResult<StoredParcelPhoto?>(null);

    public Task WriteLinkAsync(string clientPhotoId, Guid intakeId, Guid packageId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<(Guid IntakeId, Guid PackageId)?> ReadLinkAsync(string clientPhotoId, CancellationToken cancellationToken = default) =>
        Task.FromResult<(Guid IntakeId, Guid PackageId)?>(null);

    public Task<string> SaveDamageAsync(Guid intakeId, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) =>
        Task.FromResult("damage");

    public Task<string> SaveReturnAsync(Guid returnId, int sortOrder, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default) =>
        Task.FromResult("returns");

    public Task<string> SaveHandoverAsync(Guid deliveryId, string kind, ReadOnlyMemory<byte> bytes, string contentType, CancellationToken cancellationToken = default) =>
        Task.FromResult("handover");

    public Task<ParcelPhotoReadUrl?> CreateReadUrlAsync(string storageKey, TimeSpan lifetime, CancellationToken cancellationToken = default) =>
        Task.FromResult<ParcelPhotoReadUrl?>(null);

    public Task<byte[]?> ReadBytesAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<byte[]?>(null);

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        if (ThrowOnDelete)
            throw new IOException("blob delete failed");
        Deleted.Add(storageKey);
        return Task.CompletedTask;
    }
}
