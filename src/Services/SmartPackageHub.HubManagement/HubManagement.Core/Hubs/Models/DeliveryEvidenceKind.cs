using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Core.Hubs.Models
{
    /// <summary>Proof-of-delivery artifact kinds stored against a completed delivery.</summary>
    [ExcludeFromCodeCoverage]
    public static class DeliveryEvidenceKind
    {
        public const string Photo = "Photo";
        public const string Signature = "Signature";
    }
}
