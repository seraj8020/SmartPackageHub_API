namespace SmartPackageHub.Applications.Abstractions.Repositories
{
    public interface IUnitOfWork : IDisposable
    {
        Task<bool> CommitAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Runs <paramref name="action"/> while holding a Postgres transaction-scoped
        /// advisory lock for one society, so shelf allocation cannot race.
        /// </summary>
        Task<TResult> ExecuteWithSocietyShelfLockAsync<TResult>(
            Guid societyId,
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default);
    }
}
