using System.Text.Json;
using HubManagement.Application.Auth.Services;
using HubManagement.Core.Hubs.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.HubManagement.Api.Models;
using SmartPackageHub.HubManagement.Infrastructure;

namespace SmartPackageHub.HubManagement.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/data-erasure/requests")]
public sealed class AdminErasureController : ControllerBase
{
    private readonly HubDbContext _db;
    private readonly PlatformAdminSessionStore _adminSessions;

    public AdminErasureController(HubDbContext db, PlatformAdminSessionStore adminSessions)
    {
        _db = db;
        _adminSessions = adminSessions;
    }

    [HttpGet]
    [MapToApiVersion(ApiVersions.V2)]
    public async Task<ActionResult> GetQueue(CancellationToken ct)
    {
        if (!TryAdmin(out var session)) return Unauthorized(new { message = "Admin sign-in required." });
        if (!IsSocietyAdmin(session!) && !IsPlatformAdmin(session!))
            return StatusCode(403, new { message = "Admin access required." });
        var query = _db.ResidentErasureRequests.AsNoTracking();
        if (!IsPlatformAdmin(session!)) query = query.Where(x => session!.SocietyIds.Contains(x.SocietyId));
        var rows = await query.OrderBy(x => x.RequestedAtUtc).Select(x => new
        {
            x.Id, x.ResidentId, x.SocietyId, x.Status, x.RequestedAtUtc, x.SlaPausedAtUtc,
            x.DecisionReason, x.RetentionEndsAtUtc, x.CompletedAtUtc,
            ResidentName = _db.Residents.Where(r => r.Id == x.ResidentId).Select(r => r.FullName).FirstOrDefault(),
            ResidentPhone = _db.Residents.Where(r => r.Id == x.ResidentId).Select(r => r.PhoneNumber).FirstOrDefault(),
            SocietyName = _db.Societies.Where(s => s.Id == x.SocietyId).Select(s => s.Name).FirstOrDefault(),
            SupportReference = _db.SupportRequests.Where(t => t.Id == x.SupportRequestId).Select(t => t.ReferenceCode).FirstOrDefault(),
            SupportSubject = _db.SupportRequests.Where(t => t.Id == x.SupportRequestId).Select(t => t.Subject).FirstOrDefault(),
            SupportUrgency = _db.SupportRequests.Where(t => t.Id == x.SupportRequestId).Select(t => t.Urgency).FirstOrDefault(),
            SupportMessage = _db.SupportRequests.Where(t => t.Id == x.SupportRequestId).Select(t => t.Message).FirstOrDefault(),
        }).ToListAsync(ct).ConfigureAwait(false);
        return Ok(rows);
    }

    [HttpPost("{id:guid}/decision")]
    [MapToApiVersion(ApiVersions.V2)]
    public async Task<ActionResult> Decide(Guid id, [FromBody] ErasureDecision body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!TryAdmin(out var session)) return Unauthorized(new { message = "Admin sign-in required." });
        if (!IsSocietyAdmin(session!))
            return StatusCode(403, new { message = "Society admin access required to decide erasure requests." });
        var request = await _db.ResidentErasureRequests.SingleOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        if (request is null) return NotFound();
        if (!session!.SocietyIds.Contains(request.SocietyId))
            return StatusCode(403, new { message = "You cannot decide requests for another society." });
        if (body.Approve is null) return BadRequest(new { message = "Approve must be specified." });
        try { request.Decide(session.UserId, body.Approve.Value, body.Reason); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }

        _db.AuditLogs.Add(AuditLog.Create(request.SocietyId, session.UserId, nameof(ResidentErasureRequest), request.Id,
            body.Approve.Value ? "ResidentErasureApproved" : "ResidentErasureRejected", DateTime.UtcNow,
            JsonSerializer.Serialize(new { body.Reason, actorRole = session.Role })));
        if (body.Approve.Value)
        {
            var resident = await _db.Residents.SingleOrDefaultAsync(x => x.Id == request.ResidentId, ct).ConfigureAwait(false);
            if (resident is null) return NotFound(new { message = "Resident record was not found." });
            await ResidentErasureOperations.BeginRetentionAsync(_db, resident, request, ct).ConfigureAwait(false);
        }
        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Ok(ResidentErasureOperations.ToDto(request));
    }

    private bool TryAdmin(out PlatformAdminSession? session)
    {
        session = null;
        var header = Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : "";
        return token.Length > 0 && _adminSessions.TryGetSession(token, out session!);
    }

    private static bool IsPlatformAdmin(PlatformAdminSession session) =>
        session.Role.Equals("PlatformAdmin", StringComparison.OrdinalIgnoreCase);

    private static bool IsSocietyAdmin(PlatformAdminSession session) =>
        session.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
}
