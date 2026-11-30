namespace HubManagement.Application.DeliverySlots.Helpers
{
    public readonly record struct DeliverySlotWindowDefinition(
        TimeSpan Start,
        TimeSpan End,
        string Label,
        int Capacity,
        bool IsDefault);
}
