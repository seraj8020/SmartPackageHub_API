namespace SmartPackageHub.HubManagement.Api.Diagnostics;

/// <summary>Decides when a health failure or error spike should notify ops.</summary>
public static class OpsAlertGate
{
    /// <summary>True when consecutive health failures reached the threshold and the cooldown has elapsed.</summary>
    public static bool ShouldAlertHealth(
        int consecutiveFailures,
        int failureThreshold,
        DateTime utcNow,
        DateTime lastAlertUtc,
        TimeSpan cooldown)
    {
        if (consecutiveFailures < Math.Max(1, failureThreshold))
        {
            return false;
        }

        return utcNow - lastAlertUtc >= cooldown;
    }

    /// <summary>True when the recent error count reached the threshold and the cooldown has elapsed.</summary>
    public static bool ShouldAlertErrorSpike(
        int recentErrors,
        int errorThreshold,
        DateTime utcNow,
        DateTime lastAlertUtc,
        TimeSpan cooldown)
    {
        if (recentErrors < Math.Max(1, errorThreshold))
        {
            return false;
        }

        return utcNow - lastAlertUtc >= cooldown;
    }
}
