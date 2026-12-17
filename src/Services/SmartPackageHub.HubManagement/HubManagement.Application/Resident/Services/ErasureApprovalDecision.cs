namespace HubManagement.Application.HubResidents.Services
{
    public sealed record ErasureApprovalDecision(
        bool RequiresSocietyApproval,
        string ReasonCode,
        string ReasonSummary);
}
