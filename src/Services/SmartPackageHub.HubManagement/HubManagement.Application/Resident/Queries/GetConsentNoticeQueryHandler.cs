using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class GetConsentNoticeQueryHandler
        : IRequestHandler<GetConsentNoticeQuery, ConsentNoticeDto>
    {
        private readonly ResidentConsentService _consent;

        public GetConsentNoticeQueryHandler(ResidentConsentService consent) => _consent = consent;

        public Task<ConsentNoticeDto> Handle(
            GetConsentNoticeQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            return Task.FromResult(_consent.CurrentNotice);
        }
    }
}
