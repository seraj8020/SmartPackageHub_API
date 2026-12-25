using MediatR;
using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Applications.Abstractions.Commands
{
    [ExcludeFromCodeCoverage]
    public abstract record CreateCommand : IRequest<Guid>;
}
