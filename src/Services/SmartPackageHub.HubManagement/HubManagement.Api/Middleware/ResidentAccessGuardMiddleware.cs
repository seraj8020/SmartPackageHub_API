using HubManagement.Application.Auth.Services;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.HubManagement.Infrastructure;

namespace SmartPackageHub.HubManagement.Api.Middleware;

public sealed class ResidentAccessGuardMiddleware
{
    private readonly RequestDelegate _next;

    public ResidentAccessGuardMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(
        HttpContext context,
        ResidentSessionStore sessions,
        StaffSessionStore staffSessions,
        HubDbContext db)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(staffSessions);
        ArgumentNullException.ThrowIfNull(db);
        var cancellationToken = context.RequestAborted;
        var authorization = context.Request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authorization[7..].Trim();
            var staffSession = await staffSessions.GetSessionAsync(token, cancellationToken).ConfigureAwait(false);
            if (staffSession is not null && string.Equals(staffSession.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                var accountIsActive = await db.Users.AsNoTracking()
                    .AnyAsync(user => user.Id == staffSession.UserId && user.Status == "Active", cancellationToken)
                    .ConfigureAwait(false);
                var activeSocietyIds = accountIsActive
                    ? await db.UsersSocieties.AsNoTracking()
                        .Where(link => link.UserId == staffSession.UserId && staffSession.SocietyIds.Contains(link.SocietyId))
                        .Where(link => db.Societies.Any(society => society.Id == link.SocietyId && !society.IsOffboarded))
                        .Select(link => link.SocietyId)
                        .Distinct()
                        .ToListAsync(cancellationToken)
                        .ConfigureAwait(false)
                    : new List<Guid>();
                if (activeSocietyIds.Count == 0)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(new { message = "Admin access is disabled for this society." }, cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }

                if (activeSocietyIds.Count != staffSession.SocietyIds.Count ||
                    !activeSocietyIds.All(staffSession.SocietyIds.Contains))
                {
                    await staffSessions.SetSessionAsync(token, staffSession with { SocietyIds = activeSocietyIds }, cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            var session = await sessions.GetSessionAsync(token, cancellationToken).ConfigureAwait(false);
            if (session is not null)
            {
                var hasAccess = await db.Residents.AsNoTracking()
                    .AnyAsync(r => r.Id == session.ResidentId && r.IsActive &&
                        db.Societies.Any(s => s.Id == r.SocietyId && !s.IsOffboarded), cancellationToken)
                    .ConfigureAwait(false);
                if (!hasAccess)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(new { message = "Resident access is disabled." }, cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }
            }
        }

        await _next(context).ConfigureAwait(false);
    }
}
