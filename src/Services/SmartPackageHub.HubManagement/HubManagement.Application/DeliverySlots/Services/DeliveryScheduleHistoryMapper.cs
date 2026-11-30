using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.DeliverySlots.Services
{
    public static class DeliveryScheduleHistoryMapper
    {
        public static IReadOnlyList<DeliveryScheduleHistoryItemDto> Map(
            IEnumerable<DeliverySlot> slots,
            IReadOnlyList<DeliverySlotWindowDefinition> windows)
        {
            ArgumentNullException.ThrowIfNull(slots);
            var ordered = slots
                .OrderBy(slot => slot.CreatedAtUtc)
                .ThenBy(slot => slot.WindowStart)
                .ToList();

            var bookedOrdinal = 0;
            var items = new List<DeliveryScheduleHistoryItemDto>(ordered.Count);
            foreach (var slot in ordered)
            {
                var isCancelled = string.Equals(
                    slot.Status,
                    DeliverySlotWindows.StatusCancelled,
                    StringComparison.OrdinalIgnoreCase);
                var isDefaultKind = string.Equals(
                    slot.SlotKind,
                    DeliverySlot.KindDefault,
                    StringComparison.OrdinalIgnoreCase);

                string action;
                if (isDefaultKind)
                {
                    action = isCancelled ? "Default superseded" : "Default assigned";
                }
                else
                {
                    bookedOrdinal++;
                    if (isCancelled)
                        action = "Superseded";
                    else
                        action = bookedOrdinal == 1 ? "Scheduled" : "Rescheduled";
                }

                items.Add(new DeliveryScheduleHistoryItemDto
                {
                    Id = slot.Id,
                    Action = action,
                    Status = slot.Status,
                    Label = DeliverySlotWindows.LabelFor(windows, slot.WindowStart, slot.WindowEnd),
                    WindowStart = slot.WindowStart,
                    WindowEnd = slot.WindowEnd,
                    CreatedAtUtc = slot.CreatedAtUtc,
                    CancelledAtUtc = slot.CancelledAtUtc,
                    Notes = string.IsNullOrWhiteSpace(slot.Notes) ? null : slot.Notes,
                    IsCurrent = !isCancelled,
                });
            }

            return items;
        }
    }
}
