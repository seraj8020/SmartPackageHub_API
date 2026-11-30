using System.Globalization;
using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.DeliverySlots.Queries
{
    public sealed class GetSocietyDeliverySlotWindowsQueryHandler
        : IRequestHandler<GetSocietyDeliverySlotWindowsQuery, SocietyDeliverySlotWindowsCommandResult>
    {
        private readonly IRepository<Society> _societies;
        private readonly IRepository<SocietyDeliverySlotWindow> _windows;

        public GetSocietyDeliverySlotWindowsQueryHandler(
            IRepository<Society> societies,
            IRepository<SocietyDeliverySlotWindow> windows)
        {
            _societies = societies;
            _windows = windows;
        }

        public async Task<SocietyDeliverySlotWindowsCommandResult> Handle(
            GetSocietyDeliverySlotWindowsQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!CanAccessSociety(request.Role, request.SocietyIds, request.SocietyId))
                return SocietyDeliverySlotWindowsCommandResult.Deny("Not allowed for this society.");

            if (await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false) is null)
                return SocietyDeliverySlotWindowsCommandResult.NotFound("Society was not found.");

            var rows = _windows
                .FetchMulti(window => window.SocietyId == request.SocietyId, noTracking: true)
                .OrderBy(window => window.SortOrder)
                .ThenBy(window => window.StartTime)
                .ToList();

            if (rows.Count == 0)
            {
                // Return built-in template so admin UI can edit before first save.
                var seed = SocietyDeliverySlotWindowCatalog.CreateBuiltInSeed(request.SocietyId);
                return SocietyDeliverySlotWindowsCommandResult.Ok(
                    seed.Select(Map).ToList(),
                    "Showing built-in defaults (not saved yet).");
            }

            return SocietyDeliverySlotWindowsCommandResult.Ok(rows.Select(Map).ToList());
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
