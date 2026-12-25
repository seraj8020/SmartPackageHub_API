using System.Diagnostics.CodeAnalysis;
using MediatR;

namespace SmartPackageHub.Applications.Abstractions.Commands
{
    [ExcludeFromCodeCoverage]
    public abstract record Command : CommandBase<Unit>;
}
