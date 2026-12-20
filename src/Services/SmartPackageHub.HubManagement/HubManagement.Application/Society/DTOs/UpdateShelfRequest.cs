using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class UpdateShelfRequest
    {
        public string Code { get; set; } = string.Empty;
        public string TowerOrWing { get; set; } = string.Empty;
        public bool IsColdStorage { get; set; }
        /// <summary>When true, slot is for outbound returns only (same coding as intake).</summary>
        public bool IsReturnShelf { get; set; }
        public int Capacity { get; set; }
        public string Zone { get; set; } = string.Empty;
        public string Aisle { get; set; } = string.Empty;
        public int Tier { get; set; }
    }
}
