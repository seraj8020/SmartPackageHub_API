using AutoMapper;
using HubManagement.Application.Analytics.DTOs;
using HubManagement.Application.Analytics.Services;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Analytics.Queries
{
    public sealed class SearchSensitiveAuditEventsQueryHandler
        : QueryHandler<SearchSensitiveAuditEventsQuery, SensitiveAuditEventPageDto>
    {
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly IRepository<Society> _societies;
        private readonly IRepository<User> _users;

        public SearchSensitiveAuditEventsQueryHandler(
            IMapper mapper,
            IRepository<AuditLog> auditLogs,
            IRepository<Society> societies,
            IRepository<User> users) : base(mapper)
        {
            _auditLogs = auditLogs;
            _societies = societies;
            _users = users;
        }

        protected override Task<SensitiveAuditEventPageDto> HandleAsync(SearchSensitiveAuditEventsQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var page = Math.Max(1, request.Page);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);
            var societyFilter = request.SocietyId is Guid sid && sid != Guid.Empty;
            var q = string.IsNullOrWhiteSpace(request.Q) ? null : request.Q.Trim();
            var action = string.IsNullOrWhiteSpace(request.Action) ? null : request.Action.Trim();

            DateTime? fromUtc = request.FromDate is DateOnly from
                ? DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc)
                : null;
            DateTime? toExclusiveUtc = request.ToDate is DateOnly to
                ? DateTime.SpecifyKind(to.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc)
                : null;

            var rows = _auditLogs.FetchMulti(
                    log => (!societyFilter || log.SocietyId == request.SocietyId)
                           && (fromUtc == null || log.ExecutedAt >= fromUtc)
                           && (toExclusiveUtc == null || log.ExecutedAt < toExclusiveUtc)
                           && (request.EntityId == null || log.EntityId == request.EntityId),
                    noTracking: true)
                .AsEnumerable()
                .Where(log => SensitiveAuditActions.IsSensitive(log.Action))
                .Where(log => action is null || string.Equals(log.Action, action, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(log => log.ExecutedAt)
                .ThenByDescending(log => log.Id)
                .ToList();

            var societyIds = rows.Select(row => row.SocietyId).Distinct().ToList();
            var actorIds = rows.Select(row => row.UserId).Distinct().ToList();
            var societies = societyIds.Count == 0
                ? new Dictionary<Guid, string>()
                : _societies.FetchMulti(item => societyIds.Contains(item.Id), noTracking: true)
                    .AsEnumerable()
                    .ToDictionary(item => item.Id, item => item.Name);
            var actors = actorIds.Count == 0
                ? new Dictionary<Guid, string>()
                : _users.FetchMulti(item => actorIds.Contains(item.Id), noTracking: true)
                    .AsEnumerable()
                    .ToDictionary(item => item.Id, item => item.Username);

            if (q is not null)
            {
                rows = rows.Where(log =>
                {
                    societies.TryGetValue(log.SocietyId, out var societyName);
                    actors.TryGetValue(log.UserId, out var actorName);
                    return Contains(log.Action, q)
                           || Contains(log.EntityName, q)
                           || Contains(log.EntityId.ToString(), q)
                           || Contains(log.Details, q)
                           || Contains(societyName, q)
                           || Contains(actorName, q);
                }).ToList();
            }

            var total = rows.Count;
            var pageRows = rows.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            var items = pageRows.Select(log =>
            {
                societies.TryGetValue(log.SocietyId, out var societyName);
                actors.TryGetValue(log.UserId, out var actorName);
                return new SensitiveAuditEventDto
                {
                    Id = log.Id,
                    SocietyId = log.SocietyId,
                    SocietyName = societyName,
                    ActorUserId = log.UserId,
                    ActorName = actorName,
                    Action = log.Action,
                    EntityName = log.EntityName,
                    EntityId = log.EntityId,
                    ExecutedAtUtc = log.ExecutedAt,
                    Details = SensitiveAuditWriter.Sanitize(log.Details),
                };
            }).ToList();

            return Task.FromResult(new SensitiveAuditEventPageDto
            {
                Items = items,
                TotalCount = total,
                Page = page,
                PageSize = pageSize,
            });
        }

        private static bool Contains(string? value, string q) =>
            !string.IsNullOrWhiteSpace(value)
            && value.Contains(q, StringComparison.OrdinalIgnoreCase);
    }
}
