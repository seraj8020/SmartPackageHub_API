using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    /// <summary>
    /// Shelf occupancy. Default: Shelved + ReturnShelved.
    /// With IncludeDispatchedReserved: also Dispatched packages that still reference the shelf.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class ShelfInventoryDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string TowerOrWing { get; set; } = string.Empty;
        /// <summary>Shelf location zone (may differ from tower/wing label).</summary>
        public string Zone { get; set; } = string.Empty;
        public int Capacity { get; set; }
        public int PackageCount { get; set; }
        public bool IsFull { get; set; }
        public bool IsColdStorage { get; set; }
        public bool IsReturnShelf { get; set; }
        public IReadOnlyList<ShelfInventoryPackageDto> Packages { get; init; } = Array.Empty<ShelfInventoryPackageDto>();
    }
    
}
