using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.HubResidents.Services
{
    public static class DataRightsTimeline
    {
        public static int AcknowledgeBusinessDays(DataRightsOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return Math.Clamp(options.AcknowledgeBusinessDays <= 0 ? 2 : options.AcknowledgeBusinessDays, 1, 30);
        }

        public static int FulfilDays(DataRightsOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            return Math.Clamp(options.SlaDays <= 0 ? 30 : options.SlaDays, 1, 365);
        }

        public static DateTime AcknowledgeDue(DateTime requestedAtUtc, string? timeZoneId, int businessDays) =>
            SupportSlaClock.AddBusinessDays(requestedAtUtc, Math.Clamp(businessDays, 1, 30), timeZoneId);

        public static void ApplyNewRequest(
            DataSubjectRightsRequest request,
            string? timeZoneId,
            DataRightsOptions options)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(options);
            request.SetAcknowledgeDue(
                AcknowledgeDue(request.RequestedAtUtc, timeZoneId, AcknowledgeBusinessDays(options)));
        }
    }
}
