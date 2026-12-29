using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>Stores the first successful shelf assignment for an Idempotency-Key.</summary>
    public sealed class ShelfAssignIdempotency : EntityBase, IAggregateRoot
    {
        public string Key { get; private set; } = null!;
        public Guid PackageId { get; private set; }
        public string ResponseJson { get; private set; } = null!;
        public DateTime CreatedAtUtc { get; private set; }

        private ShelfAssignIdempotency()
        {
        }

        private ShelfAssignIdempotency(string key, Guid packageId, string responseJson, DateTime createdAtUtc)
        {
            Key = key;
            PackageId = packageId;
            ResponseJson = responseJson;
            CreatedAtUtc = createdAtUtc;
        }

        public static ShelfAssignIdempotency Create(
            string key,
            Guid packageId,
            string responseJson,
            DateTime createdAtUtc)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentException.ThrowIfNullOrWhiteSpace(responseJson);
            return new ShelfAssignIdempotency(key.Trim(), packageId, responseJson, createdAtUtc);
        }
    }
}
