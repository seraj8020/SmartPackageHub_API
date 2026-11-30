using HubManagement.Application.Support.DTOs;
using MediatR;

namespace HubManagement.Application.Support.Commands
{
    public sealed record UpdateFaqArticleCommand(Guid Id, string Role, FaqArticleInput Request)
        : IRequest<FaqCommandResult>;
}
