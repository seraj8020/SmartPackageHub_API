namespace SmartPackageHub.HubManagement.Api
{
    /// <summary>
    /// Limits how many arrival/damage photo uploads decode and store at once.
    /// Extra callers wait instead of all buffering large base64 bodies together.
    /// </summary>
    public sealed class PhotoUploadConcurrencyGate : IDisposable
    {
        private readonly SemaphoreSlim _slots;
        private readonly TimeSpan _queueTimeout;

        /// <summary>Creates a gate with the given in-flight upload limit and wait timeout.</summary>
        public PhotoUploadConcurrencyGate(int maxConcurrent, TimeSpan queueTimeout)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrent, 1);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(queueTimeout, TimeSpan.Zero);

            _slots = new SemaphoreSlim(maxConcurrent, maxConcurrent);
            _queueTimeout = queueTimeout;
        }

        /// <summary>Waits for an upload slot. Returns false when the wait times out.</summary>
        public Task<bool> TryEnterAsync(CancellationToken cancellationToken) =>
            _slots.WaitAsync(_queueTimeout, cancellationToken);

        /// <summary>Releases an upload slot.</summary>
        public void Exit() => _slots.Release();

        /// <inheritdoc />
        public void Dispose() => _slots.Dispose();
    }
}
