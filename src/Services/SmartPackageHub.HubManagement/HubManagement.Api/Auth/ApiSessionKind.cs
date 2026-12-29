namespace SmartPackageHub.HubManagement.Api.Auth
{
    /// <summary>Session kind required by a closed route.</summary>
    public enum ApiSessionKind
    {
        /// <summary>Any valid staff, resident, or admin session.</summary>
        Any = 0,

        /// <summary>Staff app session or admin portal session.</summary>
        StaffOrAdmin = 1,

        /// <summary>Platform or society admin portal session.</summary>
        Admin = 2,

        /// <summary>Resident OTP session.</summary>
        Resident = 3,
    }
}
