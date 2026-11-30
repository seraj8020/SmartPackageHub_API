using HubManagement.Application.Support.DTOs;
using MediatR;

namespace HubManagement.Application.Support.Commands
{
    public sealed record CreateFaqArticleCommand(string Role, FaqArticleInput Request)
        : IRequest<FaqCommandResult>;
}
