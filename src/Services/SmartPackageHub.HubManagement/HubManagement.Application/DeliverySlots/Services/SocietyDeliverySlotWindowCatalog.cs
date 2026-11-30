using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.DeliverySlots.Services
{
    /// <summary>Loads active society delivery windows, falling back to built-in 9-12 / 12-3 / 3-6 / 6-9.</summary>
    public static class SocietyDeliverySlotWindowCatalog
    {
        public static IReadOnlyList<DeliverySlotWindowDefinition> GetActiveWindows(
            IRepository<SocietyDeliverySlotWindow> windows,
            Guid societyId)
        {
            ArgumentNullException.ThrowIfNull(windows);
            if (societyId == Guid.Empty)
                return DeliverySlotWindows.FallbackDayWindows;

            var configured = windows
                .FetchMulti(window => window.SocietyId == societyId && window.IsActive, noTracking: true)
                .OrderBy(window => window.SortOrder)
                .ThenBy(window => window.StartTime)
                .Select(ToDefinition)
                .ToList();

            return configured.Count > 0
                ? configured
                : DeliverySlotWindows.FallbackDayWindows;
        }

        public static DeliverySlotWindowDefinition ToDefinition(SocietyDeliverySlotWindow window)
        {
            ArgumentNullException.ThrowIfNull(window);
            return new(
                window.StartTime.ToTimeSpan(),
                window.EndTime.ToTimeSpan(),
                window.Label,
                window.Capacity,
                window.IsDefault);
        }

        public static IReadOnlyList<SocietyDeliverySlotWindow> CreateBuiltInSeed(Guid societyId)
        {
            return DeliverySlotWindows.FallbackDayWindows
                .Select((window, index) => SocietyDeliverySlotWindow.Create(
                    societyId,
                    TimeOnly.FromTimeSpan(window.Start),
                    TimeOnly.FromTimeSpan(window.End),
                    window.Label,
                    window.Capacity,
                    window.IsDefault,
                    index))
                .ToList();
        }
    }
}
