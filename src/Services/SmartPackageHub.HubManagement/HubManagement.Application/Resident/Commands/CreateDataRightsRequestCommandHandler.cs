using System.Text.Json;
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

        public CreateDataRightsRequestCommandHandler(
            IRepository<Resident> residents,
            IRepository<Society> societies,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<DataSubjectErasureRequest> erasures,
            ResidentSoftEraseService erase,
            IOptions<DataRightsOptions> dataRights,
            IUnitOfWork unitOfWork)
        {
            _residents = residents;
            _societies = societies;
            _rights = rights;
            _erasures = erasures;
            _erase = erase;
            ArgumentNullException.ThrowIfNull(dataRights);
            _dataRights = dataRights.Value;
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
                    "Request type must be Correction or Erasure.");
            }

            var type = DataSubjectRightsRequest.NormaliseType(body.RequestType);
            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return new DataRightsCommandResult(false, "Resident was not found.", NotFound: true);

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
                DataSubjectRightsRequest.TypeCorrection =>
                    await CreateCorrectionAsync(resident, body, cancellationToken).ConfigureAwait(false),
                DataSubjectRightsRequest.TypeErasure =>
                    await CreateErasureAsync(resident, request, cancellationToken).ConfigureAwait(false),
                _ => new DataRightsCommandResult(false, "Unsupported request type.")
            };
        }

        private async Task<DataRightsCommandResult> CreateCorrectionAsync(
            Resident resident,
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
                Math.Clamp(_dataRights.SlaDays, 1, 365),
                body.Detail,
                payload);
            rights.MarkInProgress();
            _rights.Insert(rights);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new DataRightsCommandResult(
                true,
                "Correction request submitted. Society admin will verify and apply the update.",
                DataRightsRequestMapper.ToDto(rights, resident));
        }

        private async Task<DataRightsCommandResult> CreateErasureAsync(
            Resident resident,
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

            var society = await _societies.GetByIdAsync(resident.SocietyId).ConfigureAwait(false);
            if (society is null)
                return new DataRightsCommandResult(false, "Society was not found.", NotFound: true);

            var decision = ErasureApprovalPolicy.Evaluate(
                resident,
                society,
                DataSubjectErasureRequest.OriginResident);

            var rights = DataSubjectRightsRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectRightsRequest.TypeErasure,
                Math.Clamp(_dataRights.SlaDays, 1, 365),
                request.Body.Detail);
            rights.MarkInProgress();

            var erasure = DataSubjectErasureRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectErasureRequest.OriginResident,
                decision.RequiresSocietyApproval,
                decision.ReasonCode);
            rights.AttachErasureRequest(erasure.Id);

            _erasures.Insert(erasure);
            _rights.Insert(rights);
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
                    "Erase request submitted. Waiting for society approval — SLA is paused.",
                    DataRightsRequestMapper.ToDto(rights, resident));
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
                tracked.MarkDone(resident.UserId, "Soft erase completed without society approval.");
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new DataRightsCommandResult(
                    true,
                    "Your personal data has been erased (soft erase). Package photos may be purged later per retention.",
                    DataRightsRequestMapper.ToDto(tracked, resident));
            }

            return new DataRightsCommandResult(
                true,
                "Your personal data has been erased (soft erase).",
                DataRightsRequestMapper.ToDto(rights, resident));
        }
    }
}
