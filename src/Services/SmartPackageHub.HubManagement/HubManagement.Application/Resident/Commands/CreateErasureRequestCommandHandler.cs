using System.Text.Json;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class CreateErasureRequestCommandHandler
        : IRequestHandler<CreateErasureRequestCommand, ErasureCommandResult>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Society> _societies;
        private readonly IRepository<DataSubjectErasureRequest> _requests;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly ResidentSoftEraseService _erase;
        private readonly Microsoft.Extensions.Options.IOptions<SmartPackageHub.Common.ConfigOptions.DataRightsOptions> _dataRights;
        private readonly IUnitOfWork _unitOfWork;

        public CreateErasureRequestCommandHandler(
            IRepository<Resident> residents,
            IRepository<Society> societies,
            IRepository<DataSubjectErasureRequest> requests,
            IRepository<DataSubjectRightsRequest> rights,
            ResidentSoftEraseService erase,
            Microsoft.Extensions.Options.IOptions<SmartPackageHub.Common.ConfigOptions.DataRightsOptions> dataRights,
            IUnitOfWork unitOfWork)
        {
            _residents = residents;
            _societies = societies;
            _requests = requests;
            _rights = rights;
            _erase = erase;
            _dataRights = dataRights;
            _unitOfWork = unitOfWork;
        }

        public async Task<ErasureCommandResult> Handle(
            CreateErasureRequestCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!request.Confirmed)
            {
                return new ErasureCommandResult(
                    false,
                    "Confirm that you want SPH to erase your personal data.");
            }

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return new ErasureCommandResult(false, "Resident was not found.", NotFound: true);

            var open = _requests.FetchMulti(
                    row => row.ResidentId == resident.Id &&
                           (row.Status == DataSubjectErasureRequest.StatusAwaitingSocietyApproval ||
                            row.Status == DataSubjectErasureRequest.StatusSubmitted ||
                            row.Status == DataSubjectErasureRequest.StatusApproved),
                    noTracking: true)
                .ToList();
            if (open.Count > 0)
            {
                var existing = open.OrderByDescending(row => row.RequestedAtUtc).First();
                return new ErasureCommandResult(
                    false,
                    "An erase request is already in progress.",
                    ResidentSoftEraseService.ToDto(existing, resident: resident));
            }

            var society = await _societies.GetByIdAsync(resident.SocietyId).ConfigureAwait(false);
            if (society is null)
                return new ErasureCommandResult(false, "Society was not found.", NotFound: true);

            var decision = ErasureApprovalPolicy.Evaluate(
                resident,
                society,
                DataSubjectErasureRequest.OriginResident);

            var erasure = DataSubjectErasureRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectErasureRequest.OriginResident,
                decision.RequiresSocietyApproval,
                decision.ReasonCode);

            var slaDays = Math.Clamp(_dataRights.Value.SlaDays <= 0 ? 30 : _dataRights.Value.SlaDays, 1, 365);
            var rights = DataSubjectRightsRequest.Create(
                resident.Id,
                resident.SocietyId,
                DataSubjectRightsRequest.TypeErasure,
                slaDays);
            rights.MarkInProgress();
            rights.AttachErasureRequest(erasure.Id);
            if (decision.RequiresSocietyApproval)
                rights.PauseSla();

            _requests.Insert(erasure);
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
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new ErasureCommandResult(
                    true,
                    "Erase request submitted. Waiting for society approval — SLA is paused.",
                    ResidentSoftEraseService.ToDto(erasure, decision.ReasonSummary, resident));
            }

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            await _erase.CompleteSoftEraseAsync(
                    erasure,
                    resident.UserId,
                    "ErasureCompleted",
                    request.SessionToken,
                    cancellationToken)
                .ConfigureAwait(false);

            var trackedRights = await _rights.GetByIdAsync(rights.Id).ConfigureAwait(false);
            if (trackedRights is not null)
            {
                trackedRights.MarkDone(resident.UserId, "Soft erase completed without society approval.");
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return new ErasureCommandResult(
                true,
                "Your personal data has been erased (soft erase). Package photos may be purged later per retention.",
                ResidentSoftEraseService.ToDto(erasure, decision.ReasonSummary, resident));
        }
    }
}

