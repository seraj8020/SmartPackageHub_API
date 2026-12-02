using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Domains.Abstractions.Entities;
using System.ComponentModel.DataAnnotations;

namespace HubManagement.Core.Hubs.Entities
{
    public sealed class Shelf : EntityBase
    {
        public Guid SocietyId { get; private set; }

        [Required]
        public string Code { get; private set; } = null!; //shelf code unique within a society
        public string TowerOrWing { get; private set; } = null!;
        public bool IsColdStorage { get; private set; }
        /// <summary>
        /// Dedicated return rack/slot. Same Zone-Aisle-Tier coding as intake,
        /// but kept separate so courier-bound returns do not occupy intake shelves.
        /// </summary>
        public bool IsReturnShelf { get; private set; }
        public int Capacity { get; private set; }
        public ShelfLocation? Location { get; private set; } // Holds the Value Object

        private Shelf() { }
        private Shelf(
            Guid societyId,
            string code,
            string towerWing,
            bool isColdStorage,
            bool isReturnShelf,
            int capacity,
            ShelfLocation location)
        {
            this.SocietyId = societyId;
            this.Code = code;
            this.TowerOrWing = towerWing;
            this.IsColdStorage = isColdStorage;
            this.IsReturnShelf = isReturnShelf;
            this.Capacity = capacity;
            this.Location = location;

        }
        public static Shelf Create(
            Guid societyId,
            string code,
            string towerWing,
            bool isColdStorage,
            int capacity,
            ShelfLocation location,
            bool isReturnShelf = false)
        {
            return new Shelf(societyId, code, towerWing, isColdStorage, isReturnShelf, capacity, location);
        }

        public void Update(
            string code,
            string towerWing,
            bool isColdStorage,
            int capacity,
            ShelfLocation location,
            bool isReturnShelf = false)
        {
            ArgumentNullException.ThrowIfNull(location);
            Code = code;
            TowerOrWing = towerWing;
            IsColdStorage = isColdStorage;
            IsReturnShelf = isReturnShelf;
            Capacity = capacity;
            // Mutate owned Location in place — assigning a new VO instance often fails to persist Tier/Zone/Aisle in EF.
            if (Location is null)
                Location = location;
            else
                Location.Relocate(location.Zone, location.Aisle, location.Tier);
        }
    }
}
