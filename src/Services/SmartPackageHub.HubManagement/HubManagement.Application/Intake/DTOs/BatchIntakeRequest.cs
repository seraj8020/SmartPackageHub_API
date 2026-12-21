using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Intake.DTOs
{
    /// <summary>
    /// Offline staff sync payload: multiple scanned packages flushed in one request.
    /// Each item uses the same rules as POST /api/v2/intake/confirm
    /// (including clientRequestId idempotency).
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class BatchIntakeRequest
    {
        // Setter required so System.Text.Json reliably binds the offline intake queue.
#pragma warning disable CA2227
        public IList<ConfirmIntakeRequest> Items { get; set; } = new List<ConfirmIntakeRequest>();
#pragma warning restore CA2227
    }
}
