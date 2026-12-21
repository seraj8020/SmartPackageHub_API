using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.UnitTests;

internal sealed class RecordingUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    public Task<bool> CommitAsync(CancellationToken cancellationToken = default)
    {
        Commits++;
        return Task.FromResult(true);
    }

    public void Dispose()
    {
    }
}
