using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class ReplaceSocietyDeliverySlotWindowsRequest
    {
        // Setter required so System.Text.Json reliably binds admin PUT bodies.
#pragma warning disable CA2227
        public IList<SocietyDeliverySlotWindowInput> Windows { get; set; } =
            new List<SocietyDeliverySlotWindowInput>();
#pragma warning restore CA2227
    }
}

