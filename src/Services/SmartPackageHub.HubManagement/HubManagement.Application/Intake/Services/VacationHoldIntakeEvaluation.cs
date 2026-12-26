namespace HubManagement.Application.Intake.Services
{
    public sealed record VacationHoldIntakeEvaluation(
        bool Blocked,
        string? Reason,
        int RemainingHoldDays,
        int EffectiveReturnWindowDays,
        bool IsNonReturnable,
        string? MatchedPolicyLabel);
}
