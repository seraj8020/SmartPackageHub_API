using MediatR;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed record ListSocietyErasureRequestsQuery(
        Guid SocietyId,
        string ActorRole,
        IReadOnlyList<Guid> ActorSocietyIds,
        string? Status = null) : IRequest<ErasureListResult>;
}
