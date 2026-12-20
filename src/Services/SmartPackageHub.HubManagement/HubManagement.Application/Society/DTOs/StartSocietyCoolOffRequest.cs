namespace HubManagement.Application.Societies.DTOs
{
    public sealed class StartSocietyCoolOffRequest
    {
        public string ConfirmSocietyName { get; set; } = string.Empty;
        public int? CoolOffDays { get; set; }
    }
}
