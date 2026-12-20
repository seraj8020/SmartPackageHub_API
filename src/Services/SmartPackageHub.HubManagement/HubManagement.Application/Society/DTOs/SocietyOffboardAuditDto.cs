namespace HubManagement.Application.Societies.DTOs
{
    public sealed class SocietyOffboardAuditDto
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string Action { get; set; } = string.Empty;
        public DateTime ExecutedAtUtc { get; set; }
        public string? Details { get; set; }
    }
}
