namespace HubManagement.Application.DeliverySlots.DTOs
{
    public sealed class ReplaceSocietyDeliverySlotWindowsRequest
    {
        public IList<SocietyDeliverySlotWindowInput> Windows { get; } = new List<SocietyDeliverySlotWindowInput>();
    }
}
