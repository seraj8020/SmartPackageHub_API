using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SocietyDeliverySlotWindowsCommandResult
    {
        public bool Found { get; init; }
        public bool Succeeded { get; init; }
        public bool Forbidden { get; init; }
        public string Message { get; init; } = string.Empty;
        public IReadOnlyList<SocietyDeliverySlotWindowDto> Windows { get; init; } =
            Array.Empty<SocietyDeliverySlotWindowDto>();

        public static SocietyDeliverySlotWindowsCommandResult Ok(
            IReadOnlyList<SocietyDeliverySlotWindowDto> windows,
            string message = "Delivery slot windows saved.") =>
            new()
            {
                Found = true,
                Succeeded = true,
                Message = message,
                Windows = windows,
            };

        public static SocietyDeliverySlotWindowsCommandResult Fail(string message, bool found = true) =>
            new()
            {
                Found = found,
                Succeeded = false,
                Message = message,
            };

        public static SocietyDeliverySlotWindowsCommandResult NotFound(string message) =>
            new()
            {
                Found = false,
                Succeeded = false,
                Message = message,
            };

        public static SocietyDeliverySlotWindowsCommandResult Deny(string message) =>
            new()
            {
                Found = true,
                Succeeded = false,
                Forbidden = true,
                Message = message,
            };
    }
}
