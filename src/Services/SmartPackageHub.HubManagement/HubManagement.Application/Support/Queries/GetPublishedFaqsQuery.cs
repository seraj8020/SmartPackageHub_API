using HubManagement.Application.Support.DTOs;
using MediatR;

namespace HubManagement.Application.Support.Queries
{
    public sealed record GetPublishedFaqsQuery(string? Category, string? Query)
        : IRequest<IReadOnlyList<FaqArticleDto>>;
}
