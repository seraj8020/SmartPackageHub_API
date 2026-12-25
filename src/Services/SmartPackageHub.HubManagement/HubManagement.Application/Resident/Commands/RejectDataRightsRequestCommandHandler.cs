using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class RejectDataRightsRequestCommandHandler
        : IRequestHandler<RejectDataRightsRequestCommand, DataRightsCommandResult>
    {
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<DataSubjectErasureRequest> _erasures;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SensitiveAuditWriter _audit;

        public RejectDataRightsRequestCommandHandler(
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            IRepository<DataSubjectErasureRequest> erasures,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _rights = rights;
            _residents = residents;
            _erasures = erasures;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<DataRightsCommandResult> Handle(
            RejectDataRightsRequestCommand request,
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

            if (string.IsNullOrWhiteSpace(request.Note))
                return new DataRightsCommandResult(false, "A rejection reason is required.");

            if (string.Equals(rights.RequestType, DataSubjectRightsRequest.TypeErasure, StringComparison.Ordinal)
                && rights.LinkedErasureRequestId is Guid erasureId)
            {
                var erasure = await _erasures.GetByIdAsync(erasureId).ConfigureAwait(false);
                if (erasure is not null
                    && string.Equals(
                        erasure.Status,
                        DataSubjectErasureRequest.StatusAwaitingSocietyApproval,
                        StringComparison.Ordinal))
                {
                    erasure.Reject(request.ActorUserId, request.Note);
                }
            }

            rights.AppendAdminNote(request.Note);
            rights.MarkRejected(request.ActorUserId, request.Note);
            _audit.Stage(
                rights.SocietyId,
                request.ActorUserId,
                nameof(DataSubjectRightsRequest),
                rights.Id,
                SensitiveAuditActions.RightsRequestRejected,
                new { rights.RequestType, rights.Status, outcome = rights.Outcome });
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            var resident = await _residents.GetByIdAsync(rights.ResidentId).ConfigureAwait(false);
            return new DataRightsCommandResult(
                true,
                "Request rejected.",
                DataRightsRequestMapper.ToDto(rights, resident));
        }
    }
}
