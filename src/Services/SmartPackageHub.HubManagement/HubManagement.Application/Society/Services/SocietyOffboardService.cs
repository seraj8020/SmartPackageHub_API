using System.Text.Json;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Societies.DTOs;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Societies.Services
{
    public sealed class SocietyOffboardService
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
        };

        private readonly IRepository<Society> _societies;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<User> _users;
        private readonly IRepository<UserSociety> _userSocieties;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly IRepository<ConsentLog> _consents;
        private readonly IRepository<DataSubjectErasureRequest> _erasures;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<SupportRequest> _support;
        private readonly IRepository<Notification> _notifications;
        private readonly IRepository<GuestAccess> _guests;
        private readonly IRepository<VacationHold> _holds;
        private readonly ResidentOperationalPiiPurgeService _pii;
        private readonly SocietiesListCache _societiesCache;
        private readonly IUnitOfWork _unitOfWork;

        public SocietyOffboardService(
            IRepository<Society> societies,
            IRepository<Resident> residents,
            IRepository<User> users,
            IRepository<UserSociety> userSocieties,
            IRepository<Package> packages,
            IRepository<AuditLog> auditLogs,
            IRepository<ConsentLog> consents,
            IRepository<DataSubjectErasureRequest> erasures,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<SupportRequest> support,
            IRepository<Notification> notifications,
            IRepository<GuestAccess> guests,
            IRepository<VacationHold> holds,
            ResidentOperationalPiiPurgeService pii,
            SocietiesListCache societiesCache,
            IUnitOfWork unitOfWork)
        {
            _societies = societies;
            _residents = residents;
            _users = users;
            _userSocieties = userSocieties;
            _packages = packages;
            _auditLogs = auditLogs;
            _consents = consents;
            _erasures = erasures;
            _rights = rights;
            _support = support;
            _notifications = notifications;
            _guests = guests;
            _holds = holds;
            _pii = pii;
            _societiesCache = societiesCache;
            _unitOfWork = unitOfWork;
        }

        public async Task<SocietyOffboardStatusDto?> GetStatusAsync(Guid societyId, CancellationToken cancellationToken)
        {
            var society = await _societies.GetByIdAsync(societyId).ConfigureAwait(false);
            return society is null ? null : SocietyOffboardStatusDto.From(society);
        }

        public async Task<SocietyOffboardExportResult> ExportAsync(
            Guid societyId,
            Guid actorUserId,
            CancellationToken cancellationToken)
        {
            var society = await _societies.GetByIdAsync(societyId).ConfigureAwait(false);
            if (society is null)
                return SocietyOffboardExportResult.Missing();
            if (society.WipedAtUtc.HasValue)
                return SocietyOffboardExportResult.Fail("This society has already been wiped.");

            var exportPackId = Guid.NewGuid();
            var generatedAt = DateTime.UtcNow;
            var pack = BuildExportPack(society, exportPackId, generatedAt);
            var json = JsonSerializer.Serialize(pack.Payload, JsonOptions);
            society.RecordExport(exportPackId, generatedAt);
            _societies.Update(society);
            WriteAudit(
                society.Id,
                actorUserId,
                society.Id,
                "SocietyOffboardExport",
                new { exportPackId, generatedAt, residentCount = pack.ResidentCount, packageCount = pack.PackageCount });
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            _societiesCache.Invalidate();

            var safeName = string.Join("_", society.Name.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
            return SocietyOffboardExportResult.Ok(
                json,
                $"sph-offboard-{safeName}-{generatedAt:yyyyMMddHHmmss}.json",
                SocietyOffboardStatusDto.From(society));
        }

        public async Task<SocietyOffboardCommandResult> StartCoolOffAsync(
            Guid societyId,
            Guid actorUserId,
            string confirmSocietyName,
            int? coolOffDays,
            CancellationToken cancellationToken)
        {
            var society = await _societies.GetByIdAsync(societyId).ConfigureAwait(false);
            if (society is null)
                return SocietyOffboardCommandResult.Missing();

            if (!NamesMatch(society.Name, confirmSocietyName))
                return SocietyOffboardCommandResult.Fail("Type the society name exactly to confirm cool-off.");

            try
            {
                society.StartCoolOff(actorUserId, coolOffDays, DateTime.UtcNow);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException or ArgumentException)
            {
                return SocietyOffboardCommandResult.Fail(ex.Message);
            }

            _societies.Update(society);
            WriteAudit(
                society.Id,
                actorUserId,
                society.Id,
                "SocietyOffboardCoolOffStarted",
                new
                {
                    confirmSocietyName = society.Name,
                    society.OffboardCoolOffDays,
                    society.CoolOffStartedAtUtc,
                    society.CoolOffEndsAtUtc,
                    society.ExportPackId,
                    SoftBlock = true,
                });
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            _societiesCache.Invalidate();
            return SocietyOffboardCommandResult.Ok("Cool-off started. Resident and staff access is blocked.", society);
        }

        public async Task<SocietyOffboardCommandResult> WipeAsync(
            Guid societyId,
            Guid actorUserId,
            string confirmSocietyName,
            CancellationToken cancellationToken)
        {
            var society = await _societies.GetByIdAsync(societyId).ConfigureAwait(false);
            if (society is null)
                return SocietyOffboardCommandResult.Missing();

            if (!NamesMatch(society.Name, confirmSocietyName))
                return SocietyOffboardCommandResult.Fail("Type the society name exactly to confirm wipe.");

            if (!society.CoolOffEndsAtUtc.HasValue || DateTime.UtcNow < society.CoolOffEndsAtUtc.Value)
                return SocietyOffboardCommandResult.Fail("Cool-off has not ended yet.");

            var wipe = await WipeSocietyDataAsync(society, cancellationToken).ConfigureAwait(false);

            try
            {
                society.MarkWiped(actorUserId, DateTime.UtcNow);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return SocietyOffboardCommandResult.Fail(ex.Message);
            }

            var wipedName = society.Name;
            society.AnonymiseAfterWipe();
            _societies.Update(society);
            WriteAudit(
                society.Id,
                actorUserId,
                society.Id,
                "SocietyOffboardWiped",
                new
                {
                    confirmSocietyName = wipedName,
                    society.ExportPackId,
                    society.CoolOffEndsAtUtc,
                    residents = wipe.Residents,
                    packages = wipe.Packages,
                    staffWiped = wipe.StaffWiped,
                });
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            _societiesCache.Invalidate();
            return SocietyOffboardCommandResult.Ok("Society data wiped. Minimal audit residue retained.", society);
        }

        public IReadOnlyList<SocietyOffboardAuditDto> ListAudit(Guid societyId)
        {
            return _auditLogs.FetchMulti(a => a.SocietyId == societyId, noTracking: true)
                .OrderByDescending(a => a.ExecutedAt)
                .AsEnumerable()
                .Where(a =>
                    a.Action.StartsWith("SocietyOffboard", StringComparison.Ordinal) ||
                    string.Equals(a.Action, "ResidentOperationalPiiPurged", StringComparison.Ordinal) ||
                    string.Equals(a.EntityName, nameof(DataSubjectErasureRequest), StringComparison.Ordinal))
                .Take(200)
                .Select(a => new SocietyOffboardAuditDto
                {
                    Id = a.Id,
                    UserId = a.UserId,
                    Action = a.Action,
                    ExecutedAtUtc = a.ExecutedAt,
                    Details = a.Details,
                })
                .ToList();
        }

        private (object Payload, int ResidentCount, int PackageCount) BuildExportPack(
            Society society,
            Guid exportPackId,
            DateTime generatedAt)
        {
            var societyId = society.Id;
            var residents = _residents.FetchMulti(r => r.SocietyId == societyId, noTracking: true).ToList();
            var staffIds = _userSocieties.FetchMulti(l => l.SocietyId == societyId, noTracking: true)
                .Select(l => l.UserId)
                .ToHashSet();
            var staff = _users.GetAll(noTracking: true).AsEnumerable().Where(u => staffIds.Contains(u.Id)).ToList();
            var packages = _packages.FetchMulti(p => p.SocietyId == societyId, noTracking: true).ToList();
            var payload = new
            {
                ExportPackId = exportPackId,
                GeneratedAtUtc = generatedAt,
                Society = MapSociety(society),
                Residents = residents.Select(MapResident),
                Staff = staff.Select(MapStaff),
                Packages = packages.Select(MapPackage),
                ConsentLogs = _consents.FetchMulti(c => c.SocietyId == societyId, noTracking: true).AsEnumerable().Select(MapConsent),
                ErasureRequests = _erasures.FetchMulti(e => e.SocietyId == societyId, noTracking: true).AsEnumerable().Select(MapErasure),
                RightsRequests = _rights.FetchMulti(r => r.SocietyId == societyId, noTracking: true).AsEnumerable().Select(MapRights),
                SupportRequests = _support.FetchMulti(s => s.SocietyId == societyId, noTracking: true).AsEnumerable().Select(MapTicket),
                AuditLogs = _auditLogs.FetchMulti(a => a.SocietyId == societyId, noTracking: true)
                    .OrderBy(a => a.ExecutedAt)
                    .AsEnumerable()
                    .Select(MapAudit),
            };
            return (payload, residents.Count, packages.Count);
        }

        private async Task<(int Residents, int Packages, int StaffWiped)> WipeSocietyDataAsync(
            Society society,
            CancellationToken cancellationToken)
        {
            var residents = _residents.FetchMulti(r => r.SocietyId == society.Id).ToList();
            var packageCount = 0;
            foreach (var resident in residents)
            {
                await EraseResidentAccountAsync(resident, society.Id).ConfigureAwait(false);
                var counts = await _pii.PurgeResidentAsync(resident.Id, cancellationToken, forceFullAnonymise: true)
                    .ConfigureAwait(false);
                packageCount += counts.PackagesAnonymised + counts.PackagesRedactedInFlight;
            }

            foreach (var package in _packages.FetchMulti(p => p.SocietyId == society.Id && p.ResidentId == null && p.RetentionPurgedAtUtc == null))
            {
                package.AnonymiseForRetention(DateTime.UtcNow);
                _packages.Update(package);
                packageCount++;
            }

            ScrubSocietyResidue(society.Id);
            var staffWiped = await WipeSocietyStaffAsync(society.Id).ConfigureAwait(false);
            return (residents.Count, packageCount, staffWiped);
        }

        private async Task EraseResidentAccountAsync(Resident resident, Guid societyId)
        {
            if (!resident.IsActive)
                return;

            resident.ApplySoftErasure(societyId);
            var user = await _users.GetByIdAsync(resident.UserId).ConfigureAwait(false);
            if (user is not null && user.Role.Type == RoleType.Resident)
                user.ApplySoftErasure(societyId);
            _residents.Update(resident);
            if (user is not null)
                _users.Update(user);
        }

        private void ScrubSocietyResidue(Guid societyId)
        {
            foreach (var ticket in _support.FetchMulti(s => s.SocietyId == societyId))
            {
                ticket.ScrubForErasure();
                _support.Update(ticket);
            }

            foreach (var guest in _guests.FetchMulti(g => g.SocietyId == societyId))
            {
                guest.ScrubForErasure();
                _guests.Update(guest);
            }

            _notifications.Remove(_notifications.FetchMulti(n => n.SocietyId == societyId).ToList());
            foreach (var hold in _holds.FetchMulti(h => h.SocietyId == societyId && h.IsActive))
            {
                hold.Cancel();
                _holds.Update(hold);
            }
        }

        private async Task<int> WipeSocietyStaffAsync(Guid societyId)
        {
            var staffWiped = 0;
            var staffIds = _userSocieties.FetchMulti(l => l.SocietyId == societyId).Select(l => l.UserId).ToList();
            foreach (var userId in staffIds)
            {
                var otherLinks = _userSocieties.FetchMulti(l => l.UserId == userId && l.SocietyId != societyId).Any();
                var user = await _users.GetByIdAsync(userId).ConfigureAwait(false);
                if (user is null || user.Role.Type == RoleType.PlatformAdmin || otherLinks)
                    continue;
                if (user.Role.Type is not (RoleType.Admin or RoleType.Staff or RoleType.Courier))
                    continue;

                user.ApplySoftErasure(societyId);
                _users.Update(user);
                staffWiped++;
            }

            return staffWiped;
        }

        private static object MapSociety(Society society) => new
        {
            society.Id,
            society.Name,
            Street = society.Address.Street,
            City = society.Address.City,
            State = society.Address.State,
            ZipCode = society.Address.ZipCode,
            Country = society.Address.Country,
            society.ContactEmail,
            society.Phone,
            society.OnboardedAtUtc,
            society.OffboardCoolOffDays,
            society.DeliveredPackageRetentionMonths,
            society.DeliveredPackagePostRetentionAction,
        };

        private static object MapResident(Resident r) => new
        {
            r.Id,
            r.UserId,
            r.FullName,
            r.PhoneNumber,
            r.TowerWing,
            FlatNumber = r.Unit?.Value,
            r.IsActive,
            r.IsMember,
        };

        private static object MapStaff(User u) => new
        {
            u.Id,
            u.Username,
            Role = u.Role.Type.ToString(),
            u.Status,
            Email = u.ContactInfo?.Email,
            u.PhoneNumber,
        };

        private static object MapPackage(Package p) => new
        {
            p.Id,
            p.PkgNumber,
            p.CourierAwb,
            p.RecipientName,
            p.TowerWing,
            FlatNumber = p.FlatNumber?.Value,
            p.ResidentId,
            Status = p.Status.ToString(),
            p.RecievedAt,
        };

        private static object MapConsent(ConsentLog c) => new
        {
            c.Id,
            c.ResidentId,
            c.UserId,
            c.AcceptedAtUtc,
            c.Channel,
            c.NoticeVersion,
            c.PolicyVersion,
            c.Action,
            c.CoreServiceAccepted,
            c.MarketingAccepted,
            c.AnalyticsAccepted,
        };

        private static object MapErasure(DataSubjectErasureRequest e) => new
        {
            e.Id,
            e.ResidentId,
            e.Status,
            e.Origin,
            e.RequestedAtUtc,
            e.DecidedAtUtc,
            e.CompletedAtUtc,
        };

        private static object MapRights(DataSubjectRightsRequest r) => new
        {
            r.Id,
            r.ResidentId,
            r.RequestType,
            r.Status,
            r.RequestedAtUtc,
            r.CompletedAtUtc,
        };

        private static object MapTicket(SupportRequest t) => new
        {
            t.Id,
            t.ResidentId,
            t.ReferenceCode,
            t.Subject,
            t.Topic,
            t.Status,
            t.RequestedAtUtc,
            t.ResidentName,
            t.ResidentPhone,
            t.TowerWing,
            t.FlatNumber,
            t.Message,
        };

        private static object MapAudit(AuditLog a) => new
        {
            a.Id,
            a.UserId,
            a.EntityName,
            a.EntityId,
            a.Action,
            a.ExecutedAt,
            a.Details,
        };

        private void WriteAudit(Guid societyId, Guid actorUserId, Guid entityId, string action, object details)
        {
            _auditLogs.Insert(AuditLog.Create(
                societyId,
                actorUserId,
                nameof(Society),
                entityId,
                action,
                DateTime.UtcNow,
                JsonSerializer.Serialize(details)));
        }

        private static bool NamesMatch(string societyName, string? confirm) =>
            string.Equals(societyName.Trim(), (confirm ?? string.Empty).Trim(), StringComparison.Ordinal);
    }
}
