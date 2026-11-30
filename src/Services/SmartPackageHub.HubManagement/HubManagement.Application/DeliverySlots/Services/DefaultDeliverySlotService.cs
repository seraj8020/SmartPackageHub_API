using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.DeliverySlots.Services
{
    /// <summary>
    /// Keeps the society default door window on hub packages until the resident picks a slot.
    /// </summary>
    internal static class DefaultDeliverySlotService
    {
        public static string NotesFor(DeliverySlotWindowDefinition defaultWindow) =>
            $"System default door-delivery window ({defaultWindow.Label}). Available while the package is at the hub until you pick a slot.";

        public static bool EnsureDefaultForPackage(
            IRepository<DeliverySlot> slots,
            Package package,
            Guid residentId,
            DateTime utcNow,
            IDictionary<Guid, DeliverySlot> activeByPackage,
            DeliverySlotWindowDefinition defaultWindow)
        {
            ArgumentNullException.ThrowIfNull(slots);
            ArgumentNullException.ThrowIfNull(package);
            ArgumentNullException.ThrowIfNull(activeByPackage);

            if (activeByPackage.TryGetValue(package.Id, out var active))
            {
                // Resident already chose a slot - do not touch it.
                if (!DeliverySlotWindows.IsSystemDefault(active.Status))
                    return false;

                // Default expired (day passed) while package still at hub - roll to next default window.
                if (active.WindowEnd <= utcNow)
                {
                    var (nextStart, nextEnd) = DeliverySlotWindows.NextDefaultWindow(utcNow, defaultWindow);
                    active.Reschedule(nextStart, nextEnd);
                    return true;
                }

                return false;
            }

            var (windowStart, windowEnd) = DeliverySlotWindows.NextDefaultWindow(utcNow, defaultWindow);
            var created = DeliverySlot.Create(
                package.SocietyId,
                residentId,
                package.Id,
                windowStart,
                windowEnd,
                DeliverySlotWindows.StatusDefault,
                NotesFor(defaultWindow));
            slots.Insert(created);
            activeByPackage[package.Id] = created;
            return true;
        }
    }
}
