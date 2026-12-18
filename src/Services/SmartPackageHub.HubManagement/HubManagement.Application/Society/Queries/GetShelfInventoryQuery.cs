using HubManagement.Application.Societies.DTOs;
using SmartPackageHub.Applications.Abstractions.Queries;

namespace HubManagement.Application.Societies.Queries
{
    /// <param name="IncludeDispatchedReserved">
    /// When true, packages still marked Dispatched but linked to a shelf are included
    /// (admin “slot reserved until delivered”). Staff map leaves this false.
    /// </param>
    public sealed record GetShelfInventoryQuery(
        Guid SocietyId,
        bool IncludeDispatchedReserved = false) : Query<List<ShelfInventoryDto>?>;
}
