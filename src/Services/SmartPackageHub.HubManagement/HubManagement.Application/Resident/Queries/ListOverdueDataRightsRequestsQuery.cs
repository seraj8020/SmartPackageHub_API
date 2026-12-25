using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record ListOverdueDataRightsRequestsQuery(
        Guid? SocietyId,
        string Role,
        IReadOnlyList<Guid> SocietyIds)
        : IRequest<DataRightsListResult>;
}
