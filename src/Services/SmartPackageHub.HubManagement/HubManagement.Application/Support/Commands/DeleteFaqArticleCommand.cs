using HubManagement.Application.Support.DTOs;
using MediatR;

namespace HubManagement.Application.Support.Commands
{
    public sealed record DeleteFaqArticleCommand(Guid Id, string Role) : IRequest<FaqCommandResult>;
}
