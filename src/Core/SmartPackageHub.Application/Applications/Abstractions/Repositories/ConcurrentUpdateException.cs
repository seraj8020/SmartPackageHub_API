namespace SmartPackageHub.Applications.Abstractions.Repositories
{
    /// <summary>Raised when a concurrency token rejects a stale write.</summary>
    public sealed class ConcurrentUpdateException : Exception
    {
        public ConcurrentUpdateException()
        {
        }

        public ConcurrentUpdateException(string message)
            : base(message)
        {
        }

        public ConcurrentUpdateException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
