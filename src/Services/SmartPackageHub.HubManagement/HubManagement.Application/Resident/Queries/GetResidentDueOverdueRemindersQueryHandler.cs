using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using MediatR;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    /// <summary>
    /// Waiting (Shelved) packages that belong in the resident's current daily reminder slot,
    /// using each society's <see cref="Society.CollectionReminderLocalTime"/>,
    /// <see cref="Society.TimeZoneId"/> and <see cref="Society.OverdueAfterHours"/>.
    /// Product choice: one combined reminder per resident per slot listing all due packages.
    /// </summary>
    public sealed class GetResidentDueOverdueRemindersQueryHandler
        : IRequestHandler<GetResidentDueOverdueRemindersQuery, ResidentDueOverdueRemindersDto>
    {
        private const string FallbackTimeZoneId = "Asia/Kolkata";

        private static readonly Action<ILogger, string, Guid, Exception?> LogInvalidTimeZone =
            LoggerMessage.Define<string, Guid>(
                LogLevel.Warning,
                new EventId(1, nameof(GetResidentDueOverdueRemindersQueryHandler)),
                "Unknown time zone '{TimeZoneId}' for society {SocietyId}; using Asia/Kolkata for collection reminders");

        private readonly IRepository<Package> _packages;
        private readonly IRepository<Society> _societies;
        private readonly ILogger<GetResidentDueOverdueRemindersQueryHandler> _logger;

        public GetResidentDueOverdueRemindersQueryHandler(
            IRepository<Package> packages,
            IRepository<Society> societies,
            ILogger<GetResidentDueOverdueRemindersQueryHandler> logger)
        {
            _packages = packages;
            _societies = societies;
            _logger = logger;
        }

        public async Task<ResidentDueOverdueRemindersDto> Handle(
            GetResidentDueOverdueRemindersQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var waiting = await _packages.ListAsync(
                package =>
                    package.ResidentId == request.ResidentId &&
                    package.Status == PackageStatus.Shelved,
                noTracking: true,
                cancellationToken).ConfigureAwait(false);
            if (waiting.Count == 0)
                return new ResidentDueOverdueRemindersDto(null, Array.Empty<Guid>());

            var societyIds = waiting.Select(package => package.SocietyId).Distinct().ToArray();
            var societies = await _societies.ListAsync(
                society => societyIds.Contains(society.Id),
                noTracking: true,
                cancellationToken).ConfigureAwait(false);
            var societyById = societies.ToDictionary(society => society.Id);

            var nowUtc = DateTime.UtcNow;
            DateTime? latestSlotUtc = null;
            var dueIds = new List<Guid>();
            foreach (var package in waiting)
            {
                var society = societyById.GetValueOrDefault(package.SocietyId);
                var reminderTime = society?.CollectionReminderLocalTime ?? new TimeOnly(10, 0);
                var overdueAfterHours = society?.OverdueAfterHours ?? 24;
                var timeZone = ResolveTimeZone(society);

                var slotUtc = CollectionReminderSchedule.LatestSlotUtc(nowUtc, reminderTime, timeZone);
                var waitingSinceUtc = package.ShelfAssignedAtUtc ?? package.RecievedAt;
                if (!CollectionReminderSchedule.IsDue(
                        DateTime.SpecifyKind(waitingSinceUtc, DateTimeKind.Utc),
                        overdueAfterHours,
                        package.OverdueReminderDismissedAtUtc,
                        slotUtc))
                {
                    continue;
                }

                dueIds.Add(package.Id);
                if (latestSlotUtc is null || slotUtc > latestSlotUtc)
                    latestSlotUtc = slotUtc;
            }

            return new ResidentDueOverdueRemindersDto(latestSlotUtc, dueIds);
        }

        private TimeZoneInfo ResolveTimeZone(Society? society)
        {
            var id = society?.TimeZoneId;
            if (!string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
                return zone;

            if (society is not null)
                LogInvalidTimeZone(_logger, id ?? string.Empty, society.Id, null);

            return TimeZoneInfo.TryFindSystemTimeZoneById(FallbackTimeZoneId, out var fallback)
                ? fallback
                : TimeZoneInfo.CreateCustomTimeZone(FallbackTimeZoneId, TimeSpan.FromHours(5.5), FallbackTimeZoneId, FallbackTimeZoneId);
        }
    }
}
