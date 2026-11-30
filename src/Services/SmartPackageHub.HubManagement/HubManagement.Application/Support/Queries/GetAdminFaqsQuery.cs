using HubManagement.Application.Support.DTOs;
using MediatR;

namespace HubManagement.Application.Support.Queries
{
    public sealed record GetAdminFaqsQuery(string Role, string? Category, string? Query)
        : IRequest<FaqCommandResult>;
}
