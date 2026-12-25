using System.Text.Json;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Messaging.Guards;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class ApplyMyCorrectionCommandHandler
        : IRequestHandler<ApplyMyCorrectionCommand, DataRightsCommandResult>
    {
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<User> _users;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SensitiveAuditWriter _audit;

        public ApplyMyCorrectionCommandHandler(
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            IRepository<User> users,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _rights = rights;
            _residents = residents;
            _users = users;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<DataRightsCommandResult> Handle(
            ApplyMyCorrectionCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var rights = await _rights.GetByIdAsync(request.RequestId).ConfigureAwait(false);
            var gate = Validate(rights, request.ResidentId);
            if (gate is not null)
                return gate;

            var resident = await _residents.GetByIdAsync(rights!.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return new DataRightsCommandResult(false, "Resident was not found.", NotFound: true);

            var fields = ResolveFields(rights, resident, request);
            if (fields.Error is not null)
                return new DataRightsCommandResult(false, fields.Error);

            resident.UpdateAdminManagedDetails(
                fields.FullName!,
                fields.Phone!,
                fields.Tower!,
                fields.Flat!,
                resident.IsActive,
                resident.SocietyId);

            var user = await _users.GetByIdAsync(resident.UserId).ConfigureAwait(false);
            if (user is not null)
            {
                user.ChangeUsername(fields.FullName!);
                user.SetPhoneNumber(fields.Phone!);
            }

            rights.MarkDone(
                resident.UserId,
                "Correction applied by resident.",
                outcome: DataSubjectRightsRequest.OutcomeCorrected);
            _audit.Stage(
                rights.SocietyId,
                resident.UserId,
                nameof(DataSubjectRightsRequest),
                rights.Id,
                SensitiveAuditActions.RightsRequestCompleted,
                new { rights.RequestType, rights.Status, outcome = rights.Outcome });
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new DataRightsCommandResult(
                true,
                "Profile updated and correction request closed.",
                DataRightsRequestMapper.ToDto(rights, resident));
        }

        private static DataRightsCommandResult? Validate(DataSubjectRightsRequest? rights, Guid residentId)
        {
            if (rights is null)
                return new DataRightsCommandResult(false, "Request was not found.", NotFound: true);
            if (rights.ResidentId != residentId)
                return new DataRightsCommandResult(false, "Not allowed.", Forbidden: true);
            if (!string.Equals(rights.RequestType, DataSubjectRightsRequest.TypeCorrection, StringComparison.Ordinal))
                return new DataRightsCommandResult(false, "Only correction requests can be self-applied.");
            if (rights.Status is DataSubjectRightsRequest.StatusDone or DataSubjectRightsRequest.StatusRejected)
                return new DataRightsCommandResult(false, $"Request is already {rights.Status}.");
            return null;
        }

        private static (string? FullName, string? Phone, string? Tower, string? Flat, string? Error) ResolveFields(
            DataSubjectRightsRequest rights,
            Resident resident,
            ApplyMyCorrectionCommand request)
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
                    // keep overrides
                }
            }

            fullName = string.IsNullOrWhiteSpace(fullName) ? resident.FullName : fullName.Trim();
            phone = string.IsNullOrWhiteSpace(phone) ? resident.PhoneNumber : phone.Trim();
            tower = string.IsNullOrWhiteSpace(tower) ? resident.TowerWing : tower.Trim();
            flat = string.IsNullOrWhiteSpace(flat) ? resident.Unit?.Value : flat.Trim();

            if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone)
                || string.IsNullOrWhiteSpace(tower) || string.IsNullOrWhiteSpace(flat))
            {
                return (null, null, null, null, "Correction requires name, phone, tower, and flat.");
            }

            if (!PhoneNumberGuard.TryNormalizeIndiaMobile(phone, out var normalised))
                return (null, null, null, null, "Enter a valid 10-digit India mobile number.");

            return (fullName, normalised, tower, flat, null);
        }
    }
}
