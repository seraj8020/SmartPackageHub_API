using System.Text.Json;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class ApproveErasureRequestCommandHandler
        : IRequestHandler<ApproveErasureRequestCommand, ErasureCommandResult>
    {
        private readonly IRepository<DataSubjectErasureRequest> _requests;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly ResidentSoftEraseService _erase;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SensitiveAuditWriter _audit;

        public ApproveErasureRequestCommandHandler(
            IRepository<DataSubjectErasureRequest> requests,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            ResidentSoftEraseService erase,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _requests = requests;
            _rights = rights;
            _residents = residents;
            _erase = erase;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<ErasureCommandResult> Handle(
            ApproveErasureRequestCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var erasure = await _requests.GetByIdAsync(request.RequestId).ConfigureAwait(false);
            if (erasure is null)
                return new ErasureCommandResult(false, "Erase request was not found.", NotFound: true);

            if (!ErasureAccess.CanDecide(request.ActorRole, request.ActorSocietyIds, erasure.SocietyId))
            {
                return new ErasureCommandResult(
                    false,
                    "You do not have access to approve erase requests for this society.",
                    Forbidden: true);
            }

            try
            {
                erasure.Approve(request.ActorUserId, request.Note);
            }
            catch (InvalidOperationException ex)
            {
                return new ErasureCommandResult(false, ex.Message);
            }

            _erase.WriteAudit(
                erasure,
                request.ActorUserId,
                "ErasureApproved",
                JsonSerializer.Serialize(new { request.Note }));
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            await _erase.CompleteSoftEraseAsync(
                    erasure,
                    request.ActorUserId,
                    "ErasureCompleted",
                    sessionToken: null,
                    cancellationToken)
                .ConfigureAwait(false);

            await SyncLinkedRightsDoneAsync(erasure.Id, request.ActorUserId, request.Note, cancellationToken)
                .ConfigureAwait(false);

            var resident = await _residents.GetByIdAsync(erasure.ResidentId).ConfigureAwait(false);
            return new ErasureCommandResult(
                true,
                "Erase approved and soft erase completed.",
                ResidentSoftEraseService.ToDto(erasure, resident: resident));
        }

        private async Task SyncLinkedRightsDoneAsync(
            Guid erasureId,
            Guid actorUserId,
            string? note,
            CancellationToken cancellationToken)
        {
            var linked = _rights.FetchMulti(
                    r => r.LinkedErasureRequestId == erasureId
                         && (r.Status == DataSubjectRightsRequest.StatusOpen
                             || r.Status == DataSubjectRightsRequest.StatusInProgress))
                .ToList();
            if (linked.Count == 0)
                return;

            foreach (var rights in linked)
            {
                if (rights.IsSlaPaused)
                    rights.ResumeSla();
                rights.MarkDone(
                    actorUserId,
                    note ?? "Erase approved; soft erase completed.",
                    outcome: DataSubjectRightsRequest.OutcomeErased);
                _audit.Stage(
                    rights.SocietyId,
                    actorUserId,
                    nameof(DataSubjectRightsRequest),
                    rights.Id,
                    SensitiveAuditActions.RightsRequestCompleted,
                    new { rights.RequestType, rights.Status, outcome = rights.Outcome });
            }

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}

