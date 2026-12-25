namespace HubManagement.Application.HubResidents.Commands
{
    internal static class ErasureAccess
    {
        public static bool CanDecide(string role, IReadOnlyList<Guid> societyIds, Guid societyId)
        {
            if (string.Equals(role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
                return false;
            return societyIds.Any(id => id == societyId);
        }
    }
}
