using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Commands
{
    public sealed class AcknowledgeDataRightsRequestCommandHandler
        : IRequestHandler<AcknowledgeDataRightsRequestCommand, DataRightsCommandResult>
    {
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly IUnitOfWork _unitOfWork;
        private readonly SensitiveAuditWriter _audit;

        public AcknowledgeDataRightsRequestCommandHandler(
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _rights = rights;
            _residents = residents;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<DataRightsCommandResult> Handle(
            AcknowledgeDataRightsRequestCommand request,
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

            rights.Acknowledge();
            rights.AppendAdminNote("Acknowledged by admin.");
            _audit.Stage(
                rights.SocietyId,
                request.ActorUserId,
                nameof(DataSubjectRightsRequest),
                rights.Id,
                SensitiveAuditActions.RightsRequestAcknowledged,
                new { rights.RequestType, rights.Status });
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            var resident = await _residents.GetByIdAsync(rights.ResidentId).ConfigureAwait(false);
            return new DataRightsCommandResult(
                true,
                "Request acknowledged.",
                DataRightsRequestMapper.ToDto(rights, resident));
        }
    }
}
