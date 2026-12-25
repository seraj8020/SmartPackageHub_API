using System.Text.Json;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using Microsoft.Extensions.Options;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.Common.Services.Messaging.Guards;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class CreateDataRightsRequestCommandHandler
        : IRequestHandler<CreateDataRightsRequestCommand, DataRightsCommandResult>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Society> _societies;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<DataSubjectErasureRequest> _erasures;
        private readonly ResidentSoftEraseService _erase;
        private readonly DataRightsOptions _dataRights;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SensitiveAuditWriter _audit;

        public CreateDataRightsRequestCommandHandler(
            IRepository<Resident> residents,
            IRepository<Society> societies,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<DataSubjectErasureRequest> erasures,
            ResidentSoftEraseService erase,
            IOptions<DataRightsOptions> dataRights,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _residents = residents;
            _societies = societies;
            _rights = rights;
            _erasures = erasures;
            _erase = erase;
            ArgumentNullException.ThrowIfNull(dataRights);
            _dataRights = dataRights.Value;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<DataRightsCommandResult> Handle(
            CreateDataRightsRequestCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var body = request.Body;
            if (body is null)
                throw new ArgumentException("Request body is required.", nameof(request));

            if (!DataSubjectRightsRequest.IsCreatableType(body.RequestType))
            {
                return new DataRightsCommandResult(
                    false,
                    "Request type must be Access, Correction, or Erasure.");
            }

            var type = DataSubjectRightsRequest.NormaliseType(body.RequestType);
            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return new DataRightsCommandResult(false, "Resident was not found.", NotFound: true);

            var society = await _societies.GetByIdAsync(resident.SocietyId).ConfigureAwait(false);
            if (society is null)
                return new DataRightsCommandResult(false, "Society was not found.", NotFound: true);

            var openSameType = _rights.FetchMulti(
                    r => r.ResidentId == resident.Id
                         && r.RequestType == type
                         && (r.Status == DataSubjectRightsRequest.StatusOpen
                             || r.Status == DataSubjectRightsRequest.StatusInProgress),
                    noTracking: true)
                .ToList();
            if (openSameType.Count > 0)
            {
                var existing = openSameType.OrderByDescending(r => r.RequestedAtUtc).First();
                return new DataRightsCommandResult(
                    false,
                    $"A {type} request is already open.",
                    DataRightsRequestMapper.ToDto(existing, resident));
            }

            return type switch
            {
                DataSubjectRightsRequest.TypeAccess =>
                    await CreateAccessAsync(resident, society, body, cancellationToken).ConfigureAwait(false),
                DataSubjectRightsRequest.TypeCorrection =>
                    await CreateCorrectionAsync(resident, society, body, cancellationToken).ConfigureAwait(false),
                DataSubjectRightsRequest.TypeErasure =>
                    await CreateErasureAsync(resident, society, request, cancellationToken).ConfigureAwait(false),
                _ => new DataRightsCommandResult(false, "Unsupported request type.")
            };
        }

        private async Task<DataRightsCommandResult> CreateAccessAsync(
            Resident resident,
            Society society,
            CreateDataRightsRequestDto body,
            CancellationToken cancellationToken)
        {
            var rights = DataSubjectRightsRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectRightsRequest.TypeAccess,
                DataRightsTimeline.FulfilDays(_dataRights),
                body.Detail);
            DataRightsTimeline.ApplyNewRequest(rights, society.TimeZoneId, _dataRights);
            _rights.Insert(rights);
            StageRights(rights, resident.UserId, SensitiveAuditActions.RightsRequestCreated);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new DataRightsCommandResult(
                true,
                "Access request received. It will be acknowledged within 2 business days and fulfilled within 30 calendar days.",
                DataRightsRequestMapper.ToDto(rights, MapContext(resident, society)));
        }

        private async Task<DataRightsCommandResult> CreateCorrectionAsync(
            Resident resident,
            Society society,
            CreateDataRightsRequestDto body,
            CancellationToken cancellationToken)
        {
            var payload = JsonSerializer.Serialize(new
            {
                fullName = body.FullName?.Trim(),
                phoneNumber = body.PhoneNumber?.Trim(),
                towerWing = body.TowerWing?.Trim(),
                flatNumber = body.FlatNumber?.Trim(),
            });

            if (string.IsNullOrWhiteSpace(body.FullName)
                && string.IsNullOrWhiteSpace(body.PhoneNumber)
                && string.IsNullOrWhiteSpace(body.TowerWing)
                && string.IsNullOrWhiteSpace(body.FlatNumber))
            {
                return new DataRightsCommandResult(
                    false,
                    "Provide at least one correction field (name, phone, tower, or flat).");
            }

            if (!string.IsNullOrWhiteSpace(body.PhoneNumber)
                && !PhoneNumberGuard.TryNormalizeIndiaMobile(body.PhoneNumber, out _))
            {
                return new DataRightsCommandResult(false, "Enter a valid 10-digit India mobile number.");
            }

            var rights = DataSubjectRightsRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectRightsRequest.TypeCorrection,
                DataRightsTimeline.FulfilDays(_dataRights),
                body.Detail,
                payload);
            DataRightsTimeline.ApplyNewRequest(rights, society.TimeZoneId, _dataRights);
            _rights.Insert(rights);
            StageRights(rights, resident.UserId, SensitiveAuditActions.RightsRequestCreated);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new DataRightsCommandResult(
                true,
                "Correction request received. It will be acknowledged within 2 business days and fulfilled within 30 calendar days.",
                DataRightsRequestMapper.ToDto(rights, MapContext(resident, society)));
        }

        private async Task<DataRightsCommandResult> CreateErasureAsync(
            Resident resident,
            Society society,
            CreateDataRightsRequestCommand request,
            CancellationToken cancellationToken)
        {
            if (request.Body is null || !request.Body.Confirmed)
            {
                return new DataRightsCommandResult(
                    false,
                    "Confirm that you want SPH to erase your personal data.");
            }

            var openErase = _erasures.FetchMulti(
                    row => row.ResidentId == resident.Id &&
                           (row.Status == DataSubjectErasureRequest.StatusAwaitingSocietyApproval ||
                            row.Status == DataSubjectErasureRequest.StatusSubmitted ||
                            row.Status == DataSubjectErasureRequest.StatusApproved),
                    noTracking: true)
                .ToList();
            if (openErase.Count > 0)
            {
                return new DataRightsCommandResult(
                    false,
                    "An erase request is already in progress.");
            }

            var decision = ErasureApprovalPolicy.Evaluate(
                resident,
                society,
                DataSubjectErasureRequest.OriginResident);

            var rights = DataSubjectRightsRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectRightsRequest.TypeErasure,
                DataRightsTimeline.FulfilDays(_dataRights),
                request.Body.Detail);
            DataRightsTimeline.ApplyNewRequest(rights, society.TimeZoneId, _dataRights);

            var erasure = DataSubjectErasureRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectErasureRequest.OriginResident,
                decision.RequiresSocietyApproval,
                decision.ReasonCode);
            rights.AttachErasureRequest(erasure.Id);

            _erasures.Insert(erasure);
            _rights.Insert(rights);
            StageRights(rights, resident.UserId, SensitiveAuditActions.RightsRequestCreated);
            _erase.WriteAudit(
                erasure,
                resident.UserId,
                "ErasureRequested",
                JsonSerializer.Serialize(new
                {
                    decision.RequiresSocietyApproval,
                    decision.ReasonCode,
                    decision.ReasonSummary,
                    RightsRequestId = rights.Id,
                }));

            if (decision.RequiresSocietyApproval)
            {
                rights.PauseSla();
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new DataRightsCommandResult(
                    true,
                    "Erase request received. Waiting for society approval — fulfilment SLA is paused.",
                    DataRightsRequestMapper.ToDto(rights, MapContext(resident, society)));
            }

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            await _erase.CompleteSoftEraseAsync(
                    erasure,
                    resident.UserId,
                    "ErasureCompleted",
                    request.SessionToken,
                    cancellationToken)
                .ConfigureAwait(false);

            var tracked = await _rights.GetByIdAsync(rights.Id).ConfigureAwait(false);
            if (tracked is not null)
            {
                tracked.MarkDone(
                    resident.UserId,
                    "Soft erase completed without society approval.",
                    outcome: DataSubjectRightsRequest.OutcomeErased);
                StageRights(tracked, resident.UserId, SensitiveAuditActions.RightsRequestCompleted, tracked.Outcome);
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new DataRightsCommandResult(
                    true,
                    "Your personal data has been erased (soft erase). Package photos may be purged later per retention.",
                    DataRightsRequestMapper.ToDto(tracked, MapContext(resident, society)));
            }

            return new DataRightsCommandResult(
                true,
                "Your personal data has been erased (soft erase).",
                DataRightsRequestMapper.ToDto(rights, MapContext(resident, society)));
        }

        private void StageRights(
            DataSubjectRightsRequest rights,
            Guid actorUserId,
            string action,
            string? outcome = null)
        {
            _audit.Stage(
                rights.SocietyId,
                actorUserId,
                nameof(DataSubjectRightsRequest),
                rights.Id,
                action,
                new { rights.RequestType, rights.Status, outcome });
        }

        private DataRightsMapContext MapContext(Resident resident, Society society) =>
            new()
            {
                Resident = resident,
                TimeZoneId = society.TimeZoneId,
                AcknowledgeBusinessDays = DataRightsTimeline.AcknowledgeBusinessDays(_dataRights),
                FulfilDays = DataRightsTimeline.FulfilDays(_dataRights),
                SocietyName = society.Name,
            };
    }
}
