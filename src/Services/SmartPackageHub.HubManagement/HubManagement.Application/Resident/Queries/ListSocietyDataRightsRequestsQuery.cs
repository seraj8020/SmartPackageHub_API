using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record ListSocietyDataRightsRequestsQuery(
        Guid SocietyId,
        string Role,
        IReadOnlyList<Guid> SocietyIds,
        string? Status,
        string? RequestType)
        : IRequest<DataRightsListResult>;
}
