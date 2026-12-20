using HubManagement.Application.Auth.Services;
using HubManagement.Application.Societies.Services;

namespace SmartPackageHub.HubManagement.Api.Middleware
{
    /// <summary>
    /// During society cool-off and after wipe, resident/staff/society-admin sessions fail closed.
    /// Platform admin sessions remain readable for export follow-up and audit.
    /// </summary>
    public sealed class SocietyAccessBlockMiddleware
    {
        private readonly RequestDelegate _next;

        public SocietyAccessBlockMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(
            HttpContext context,
            PlatformAdminSessionStore adminSessions,
            StaffSessionStore staffSessions,
            ResidentSessionStore residentSessions,
            SocietyAccessService access)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(adminSessions);
            ArgumentNullException.ThrowIfNull(staffSessions);
            ArgumentNullException.ThrowIfNull(residentSessions);
            ArgumentNullException.ThrowIfNull(access);

            if (ShouldSkip(context.Request.Path) ||
                !await ShouldBlockAsync(context, adminSessions, staffSessions, residentSessions, access)
                    .ConfigureAwait(false))
            {
                await _next(context).ConfigureAwait(false);
                return;
            }

            await WriteBlocked(context).ConfigureAwait(false);
        }

        private static async Task<bool> ShouldBlockAsync(
            HttpContext context,
            PlatformAdminSessionStore adminSessions,
            StaffSessionStore staffSessions,
            ResidentSessionStore residentSessions,
            SocietyAccessService access)
        {
            var token = ReadBearer(context);
            if (string.IsNullOrWhiteSpace(token))
                return false;

            if (adminSessions.TryGetSession(token, out var admin))
            {
                if (string.Equals(admin.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase))
                    return false;
                if (string.Equals(admin.Role, "Admin", StringComparison.OrdinalIgnoreCase))
                    return IsFullyBlocked(access, admin.SocietyIds);
            }

            try
            {
                var staff = await staffSessions.GetSessionAsync(token, context.RequestAborted).ConfigureAwait(false);
                if (staff is not null)
                {
                    if (IsFullyBlocked(access, staff.SocietyIds))
                        return true;
                    if (TryReadSocietyId(context.Request.Path, out var societyId) && access.IsAccessBlocked(societyId))
                        return true;
                }

                var resident = await residentSessions.GetSessionAsync(token, context.RequestAborted).ConfigureAwait(false);
                return resident is not null && access.IsResidentSocietyBlocked(resident.ResidentId);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Session cache outages must not 500 platform-admin offboard or other authorised reads.
                return false;
            }
        }

        private static bool IsFullyBlocked(SocietyAccessService access, IReadOnlyList<Guid> societyIds) =>
            societyIds.Count > 0 && access.FilterLiveSocietyIds(societyIds).Count == 0;

        private static bool ShouldSkip(PathString path)
        {
            var value = path.Value ?? string.Empty;
            return value.StartsWith("/healthz", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("/liveness", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase)
                || value.Contains("/auth", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ReadBearer(HttpContext context)
        {
            var auth = context.Request.Headers.Authorization.ToString();
            return auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth["Bearer ".Length..].Trim()
                : null;
        }

        private static bool TryReadSocietyId(PathString path, out Guid societyId)
        {
            societyId = Guid.Empty;
            var parts = (path.Value ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length - 1; i++)
            {
                if (!parts[i].Equals("societies", StringComparison.OrdinalIgnoreCase))
                    continue;
                return Guid.TryParse(parts[i + 1], out societyId);
            }

            return false;
        }

        private static async Task WriteBlocked(HttpContext context)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { Message = SocietyAccessService.BlockedMessage })
                .ConfigureAwait(false);
        }
    }
}
