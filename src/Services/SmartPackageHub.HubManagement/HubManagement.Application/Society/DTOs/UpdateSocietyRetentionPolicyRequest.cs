using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class UpdateSocietyRetentionPolicyRequest
    {
        /// <summary>12–24 months (society/DPA override; platform default is 24).</summary>
        public int DeliveredPackageRetentionMonths { get; set; } = 24;

        /// <summary>Anonymise or HardDelete.</summary>
        public string DeliveredPackagePostRetentionAction { get; set; } = "Anonymise";
    }
}
