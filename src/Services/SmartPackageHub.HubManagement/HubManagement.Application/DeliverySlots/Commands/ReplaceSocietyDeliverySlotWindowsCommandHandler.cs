using System.Globalization;
using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.DeliverySlots.Commands
{
    public sealed class ReplaceSocietyDeliverySlotWindowsCommandHandler
        : IRequestHandler<ReplaceSocietyDeliverySlotWindowsCommand, SocietyDeliverySlotWindowsCommandResult>
    {
        private readonly IRepository<Society> _societies;
        private readonly IRepository<SocietyDeliverySlotWindow> _windows;
        private readonly IUnitOfWork _unitOfWork;

        public ReplaceSocietyDeliverySlotWindowsCommandHandler(
            IRepository<Society> societies,
            IRepository<SocietyDeliverySlotWindow> windows,
            IUnitOfWork unitOfWork)
        {
            _societies = societies;
            _windows = windows;
            _unitOfWork = unitOfWork;
        }

        public async Task<SocietyDeliverySlotWindowsCommandResult> Handle(
            ReplaceSocietyDeliverySlotWindowsCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var payload = request.Request ?? throw new ArgumentNullException(nameof(request));

            if (!CanAccessSociety(request.Role, request.SocietyIds, request.SocietyId))
                return SocietyDeliverySlotWindowsCommandResult.Deny("Not allowed for this society.");

            if (await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false) is null)
                return SocietyDeliverySlotWindowsCommandResult.NotFound("Society was not found.");

            var inputs = payload.Windows.ToList();
            var validation = Validate(inputs);
            if (validation is not null)
                return SocietyDeliverySlotWindowsCommandResult.Fail(validation);

            var existing = _windows
                .FetchMulti(window => window.SocietyId == request.SocietyId)
                .ToList();
            foreach (var obsolete in existing)
                _windows.Delete(obsolete);

            var saved = new List<SocietyDeliverySlotWindow>();
            var ordered = inputs
                .Select((item, index) => (Item: item, Index: index))
                .OrderBy(row => row.Item.SortOrder)
                .ThenBy(row => row.Index)
                .ToList();

            for (var i = 0; i < ordered.Count; i++)
            {
                var item = ordered[i].Item;
                var start = ParseTime(item.StartTime);
                var end = ParseTime(item.EndTime);
                var sortOrder = item.SortOrder >= 0 ? item.SortOrder : i;
                var entity = SocietyDeliverySlotWindow.Create(
                    request.SocietyId,
                    start,
                    end,
                    item.Label,
                    item.Capacity,
                    item.IsDefault,
                    sortOrder);
                if (!item.IsActive)
                {
                    entity.Update(start, end, item.Label, item.Capacity, item.IsDefault, sortOrder, false);
                }

                _windows.Insert(entity);
                saved.Add(entity);
            }

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            return SocietyDeliverySlotWindowsCommandResult.Ok(
                saved
                    .OrderBy(window => window.SortOrder)
                    .ThenBy(window => window.StartTime)
                    .Select(Map)
                    .ToList());
        }

        private static string? Validate(List<SocietyDeliverySlotWindowInput> inputs)
        {
            if (inputs.Count == 0)
                return "Add at least one delivery window.";

            var active = inputs.Where(item => item.IsActive).ToList();
            if (active.Count == 0)
                return "At least one window must be active.";

            if (active.Count(item => item.IsDefault) != 1)
                return "Exactly one active window must be marked as the default.";

            var parsed = new List<(TimeOnly Start, TimeOnly End, string Label)>();
            foreach (var item in inputs)
            {
                if (!TryParseTime(item.StartTime, out var start) || !TryParseTime(item.EndTime, out var end))
                    return $"Invalid time for window '{item.Label}'. Use HH:mm.";
                if (start >= end)
                    return $"Start must be before end for window '{item.Label}'.";
                if (item.Capacity < 1 || item.Capacity > 500)
                    return $"Capacity for '{item.Label}' must be 1–500.";
                if (string.IsNullOrWhiteSpace(item.Label) || item.Label.Trim().Length > 40)
                    return "Each window needs a label (1–40 characters).";

                foreach (var other in parsed)
                {
                    if (start < other.End && end > other.Start)
                        return $"Windows '{item.Label}' and '{other.Label}' overlap.";
                }

                parsed.Add((start, end, item.Label.Trim()));
            }

            return null;
        }

        private static TimeOnly ParseTime(string value) =>
            TryParseTime(value, out var time)
                ? time
                : throw new ArgumentException($"Invalid time '{value}'.", nameof(value));

        private static bool TryParseTime(string? value, out TimeOnly time)
        {
            time = default;
            if (string.IsNullOrWhiteSpace(value))
                return false;
            var trimmed = value.Trim();
            return TimeOnly.TryParseExact(
                       trimmed,
                       "HH:mm",
                       CultureInfo.InvariantCulture,
                       DateTimeStyles.None,
                       out time)
                   || TimeOnly.TryParseExact(
                       trimmed,
                       "H:mm",
                       CultureInfo.InvariantCulture,
                       DateTimeStyles.None,
                       out time)
                   || TimeOnly.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        }

        private static SocietyDeliverySlotWindowDto Map(SocietyDeliverySlotWindow window) =>
            new()
            {
                Id = window.Id,
                SocietyId = window.SocietyId,
                StartTime = window.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                EndTime = window.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                Label = window.Label,
                Capacity = window.Capacity,
                IsDefault = window.IsDefault,
                SortOrder = window.SortOrder,
                IsActive = window.IsActive,
            };

        private static bool CanAccessSociety(string role, IReadOnlyCollection<Guid> societyIds, Guid societyId)
        {
            if (string.Equals(role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase))
                return true;
            return societyIds.Contains(societyId);
        }
    }
}
