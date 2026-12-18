using System.Text.Json;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class RejectErasureRequestCommandHandler
        : IRequestHandler<RejectErasureRequestCommand, ErasureCommandResult>
    {
        private readonly IRepository<DataSubjectErasureRequest> _requests;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly ResidentSoftEraseService _erase;
        private readonly IUnitOfWork _unitOfWork;

        public RejectErasureRequestCommandHandler(
            IRepository<DataSubjectErasureRequest> requests,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            ResidentSoftEraseService erase,
            IUnitOfWork unitOfWork)
        {
            _requests = requests;
            _rights = rights;
            _residents = residents;
            _erase = erase;
            _unitOfWork = unitOfWork;
        }

        public async Task<ErasureCommandResult> Handle(
            RejectErasureRequestCommand request,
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
                    "You do not have access to reject erase requests for this society.",
                    Forbidden: true);
            }

            try
            {
                erasure.Reject(request.ActorUserId, request.Note);
            }
            catch (InvalidOperationException ex)
            {
                return new ErasureCommandResult(false, ex.Message);
            }

            var linked = _rights.FetchMulti(
                    r => r.LinkedErasureRequestId == erasure.Id
                         && (r.Status == DataSubjectRightsRequest.StatusOpen
                             || r.Status == DataSubjectRightsRequest.StatusInProgress))
                .ToList();
            foreach (var rights in linked)
                rights.MarkRejected(request.ActorUserId, request.Note ?? "Erase rejected by society admin.");

            _erase.WriteAudit(
                erasure,
                request.ActorUserId,
                "ErasureRejected",
                JsonSerializer.Serialize(new { request.Note }));
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            var resident = await _residents.GetByIdAsync(erasure.ResidentId).ConfigureAwait(false);
            return new ErasureCommandResult(
                true,
                "Erase request rejected.",
                ResidentSoftEraseService.ToDto(erasure, resident: resident));
        }
    }
}

