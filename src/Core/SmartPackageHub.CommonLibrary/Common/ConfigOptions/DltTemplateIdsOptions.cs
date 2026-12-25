using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>
    /// TRAI/DLT registered transactional template Message IDs (Fast2SMS <c>message</c> field on route=dlt).
    /// All resident SMS must resolve to one of these — no promotional templates.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class DltTemplateIdsOptions
    {
        /// <summary>Login OTP transactional template.</summary>
        public string LoginOtp { get; set; } = string.Empty;

        /// <summary>Pickup / handover OTP transactional template.</summary>
        public string PickupOtp { get; set; } = string.Empty;

        /// <summary>Parcel-ready and other service-alert transactional template.</summary>
        public string ParcelReady { get; set; } = string.Empty;
    }
}
