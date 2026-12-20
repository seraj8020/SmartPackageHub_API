using System.Diagnostics.CodeAnalysis;
using SmartPackageHub.Domains.Abstractions.Models;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class UpdateSocietyRequest
    {
        public string? Name { get; set; }
        public AddressData? Address { get; set; }
        public string? ContactEmail { get; set; }
        public string? Phone { get; set; }

        /// <summary>Optional 12–24 month delivered-package retention override.</summary>
        public int? DeliveredPackageRetentionMonths { get; set; }

        /// <summary>Optional Anonymise or HardDelete.</summary>
        public string? DeliveredPackagePostRetentionAction { get; set; }
    }
}
