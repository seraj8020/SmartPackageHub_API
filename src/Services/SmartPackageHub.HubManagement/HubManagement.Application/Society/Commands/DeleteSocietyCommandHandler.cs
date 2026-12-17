using HubManagement.Application.Societies.DTOs;
using HubManagement.Core.Hubs.Entities;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Societies.Commands
{
    public sealed class DeleteSocietyCommandHandler : UpdateCommandHandler<DeleteSocietyCommand, DeleteCommandResult>
    {
        private static readonly Action<ILogger, Guid, Exception?> LogDeleteSociety =
            LoggerMessage.Define<Guid>(
                LogLevel.Information,
                new EventId(1, nameof(DeleteSocietyCommandHandler)),
                "Offboarded society {SocietyId}");
        private readonly IRepository<Society> _societies;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<User> _users;
        private readonly IRepository<UserSociety> _userSocieties;
        private readonly IRepository<ResidentErasureRequest> _erasureRequests;
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly ILogger<DeleteSocietyCommandHandler> _logger;

        public DeleteSocietyCommandHandler(
            IRepository<Society> societies,
            IRepository<Resident> residents,
            IRepository<User> users,
            IRepository<UserSociety> userSocieties,
            IRepository<ResidentErasureRequest> erasureRequests,
            IRepository<AuditLog> auditLogs,
            ILogger<DeleteSocietyCommandHandler> logger,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _societies = societies;
            _residents = residents;
            _users = users;
            _userSocieties = userSocieties;
            _erasureRequests = erasureRequests;
            _auditLogs = auditLogs;
            _logger = logger;
        }

        public override async Task<DeleteCommandResult> Handle(DeleteSocietyCommand request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var society = await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false);
            if (society == null)
                return new DeleteCommandResult(false);

            society.MarkOffboarded();
            var residents = _residents.GetAll(noTracking: false).Where(x => x.SocietyId == society.Id).ToList();
            var requests = _erasureRequests.GetAll(noTracking: false).Where(x => x.SocietyId == society.Id).ToList();
            var societyLinks = _userSocieties.GetAll(noTracking: false).ToList();
            var allSocieties = _societies.GetAll().ToList();
            var linkedAdminIds = societyLinks.Where(link => link.SocietyId == society.Id)
                .Select(link => link.UserId).Distinct().ToList();
            var admins = _users.GetAll(noTracking: false)
                .Where(user => linkedAdminIds.Contains(user.Id) && user.Role.Type == HubManagement.Core.Hubs.Models.RoleType.Admin)
                .ToList();
            foreach (var admin in admins)
            {
                var hasOtherLiveSociety = societyLinks.Where(link => link.UserId == admin.Id && link.SocietyId != society.Id)
                    .Any(link => allSocieties.Any(other => other.Id == link.SocietyId && !other.IsOffboarded));
                if (!hasOtherLiveSociety)
                    admin.LockAdminAccountForSocietyOffboarding();
            }
            var now = DateTime.UtcNow;
            foreach (var resident in residents)
            {
                var latestRequest = requests.Where(x => x.ResidentId == resident.Id)
                    .OrderByDescending(x => x.RequestedAtUtc).FirstOrDefault();
                if (string.Equals(latestRequest?.Status, "Completed", StringComparison.Ordinal)) continue;
                var activeRequest = requests.FirstOrDefault(x => x.ResidentId == resident.Id &&
                    (string.Equals(x.Status, "Awaiting society approval", StringComparison.Ordinal) ||
                     string.Equals(x.Status, "Processing", StringComparison.Ordinal) ||
                     string.Equals(x.Status, "Retention", StringComparison.Ordinal)));
                if (activeRequest is null)
                {
                    activeRequest = ResidentErasureRequest.Create(resident.Id, society.Id, false, "Society offboarded");
                    _erasureRequests.Insert(activeRequest);
                    requests.Add(activeRequest);
                }
                resident.LockForErasureRetention();
                var account = await _users.FirstOrDefaultAsync(x => x.Id == resident.UserId).ConfigureAwait(false);
                account?.LockResidentAccountForErasureRetention();
                if (string.Equals(activeRequest.Status, "Awaiting society approval", StringComparison.Ordinal) ||
                    string.Equals(activeRequest.Status, "Processing", StringComparison.Ordinal))
                    activeRequest.StartRetentionAfterOffboarding(now);

                if (activeRequest.RetentionStartedAtUtc == now)
                    _auditLogs.Insert(AuditLog.Create(society.Id, resident.UserId, nameof(ResidentErasureRequest), activeRequest.Id,
                        "SocietyOffboardRetentionStarted", now, "Resident access disabled; data retained for 60 days before purge."));
            }
            await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            LogDeleteSociety(_logger, society.Id, null);
            return new DeleteCommandResult(true);
        }
    }
}
