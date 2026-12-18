namespace SmartPackageHub.Common.Services.Ops.Abstractions
{
    /// <summary>Notifies ops when a background retention/purge job fails (no silent pile-up).</summary>
    public interface IOpsJobAlerter
    {
        Task NotifyFailureAsync(
            string jobName,
            string summary,
            Exception? exception,
            CancellationToken cancellationToken = default);
    }
}
