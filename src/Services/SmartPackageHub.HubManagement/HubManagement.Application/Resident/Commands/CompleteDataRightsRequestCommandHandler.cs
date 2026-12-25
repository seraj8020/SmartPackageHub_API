using System.Text.Json;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Messaging.Guards;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class CompleteDataRightsRequestCommandHandler
        : IRequestHandler<CompleteDataRightsRequestCommand, DataRightsCommandResult>
    {
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Society> _societies;
        private readonly IRepository<User> _users;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SensitiveAuditWriter _audit;

        public CompleteDataRightsRequestCommandHandler(
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            IRepository<Society> societies,
            IRepository<User> users,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _rights = rights;
            _residents = residents;
            _societies = societies;
            _users = users;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<DataRightsCommandResult> Handle(
            CompleteDataRightsRequestCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var rights = await _rights.GetByIdAsync(request.RequestId).ConfigureAwait(false);
            if (rights is null)
                return new DataRightsCommandResult(false, "Request was not found.", NotFound: true);

            if (!ErasureAccess.CanDecide(request.Role, request.SocietyIds, rights.SocietyId))
                return new DataRightsCommandResult(false, "Not allowed for this society.", Forbidden: true);

            if (rights.Status is DataSubjectRightsRequest.StatusDone or DataSubjectRightsRequest.StatusRejected)
                return new DataRightsCommandResult(false, $"Request is already {rights.Status}.");

            if (string.Equals(rights.RequestType, DataSubjectRightsRequest.TypeErasure, StringComparison.Ordinal))
            {
                return new DataRightsCommandResult(
                    false,
                    "Complete erasure via Approve on the linked erase request (society approval flow).");
            }

            var resident = await _residents.GetByIdAsync(rights.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return new DataRightsCommandResult(false, "Resident was not found.", NotFound: true);

            if (string.Equals(rights.RequestType, DataSubjectRightsRequest.TypeCorrection, StringComparison.Ordinal))
            {
                var applied = await ApplyCorrectionAsync(rights, resident, request, cancellationToken)
                    .ConfigureAwait(false);
                if (!applied.Succeeded)
                    return applied;
            }

            if (string.Equals(rights.RequestType, DataSubjectRightsRequest.TypeAccess, StringComparison.Ordinal))
            {
                var society = await _societies.GetByIdAsync(rights.SocietyId).ConfigureAwait(false);
                rights.SetAccessExport(ResidentAccessExportBuilder.Build(resident, society, rights));
            }

            rights.AppendAdminNote(request.Note);
            rights.MarkDone(
                request.ActorUserId,
                request.Note ?? "Completed by admin.",
                outcome: string.Equals(rights.RequestType, DataSubjectRightsRequest.TypeAccess, StringComparison.Ordinal)
                    ? DataSubjectRightsRequest.OutcomeExportDelivered
                    : DataSubjectRightsRequest.OutcomeCorrected);
            _audit.Stage(
                rights.SocietyId,
                request.ActorUserId,
                nameof(DataSubjectRightsRequest),
                rights.Id,
                SensitiveAuditActions.RightsRequestCompleted,
                new { rights.RequestType, rights.Status, outcome = rights.Outcome });
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new DataRightsCommandResult(
                true,
                "Request marked Done.",
                DataRightsRequestMapper.ToDto(
                    rights,
                    new DataRightsMapContext { Resident = resident }));
        }

        private async Task<DataRightsCommandResult> ApplyCorrectionAsync(
            DataSubjectRightsRequest rights,
            Resident resident,
            CompleteDataRightsRequestCommand request,
            CancellationToken cancellationToken)
        {
            string? fullName = request.FullName;
            string? phone = request.PhoneNumber;
            string? tower = request.TowerWing;
            string? flat = request.FlatNumber;

            if (!string.IsNullOrWhiteSpace(rights.RequestPayloadJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(rights.RequestPayloadJson);
                    var root = doc.RootElement;
                    fullName ??= root.TryGetProperty("fullName", out var n) ? n.GetString() : null;
                    phone ??= root.TryGetProperty("phoneNumber", out var p) ? p.GetString() : null;
                    tower ??= root.TryGetProperty("towerWing", out var t) ? t.GetString() : null;
                    flat ??= root.TryGetProperty("flatNumber", out var f) ? f.GetString() : null;
                }
                catch (JsonException)
                {
                    // keep overrides only
                }
            }

            fullName = string.IsNullOrWhiteSpace(fullName) ? resident.FullName : fullName.Trim();
            phone = string.IsNullOrWhiteSpace(phone) ? resident.PhoneNumber : phone.Trim();
            tower = string.IsNullOrWhiteSpace(tower) ? resident.TowerWing : tower.Trim();
            flat = string.IsNullOrWhiteSpace(flat) ? resident.Unit?.Value : flat.Trim();

            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone)
                || string.IsNullOrWhiteSpace(tower) || string.IsNullOrWhiteSpace(flat))
            {
                return new DataRightsCommandResult(
                    false,
                    "Correction requires name, phone, tower, and flat.");
            }

            if (!PhoneNumberGuard.TryNormalizeIndiaMobile(phone, out var normalised))
                return new DataRightsCommandResult(false, "Invalid India mobile number for correction.");

            resident.UpdateAdminManagedDetails(
                fullName,
                normalised,
                tower,
                flat,
                resident.IsActive,
                resident.SocietyId);

            var user = await _users.GetByIdAsync(resident.UserId).ConfigureAwait(false);
            if (user is not null)
            {
                user.ChangeUsername(fullName);
                user.SetPhoneNumber(normalised);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new DataRightsCommandResult(true, "Correction applied.");
        }
    }
}
