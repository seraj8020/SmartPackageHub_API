using System.Text.Json;
using HubManagement.Application.Auth.Services;
using HubManagement.Core.Hubs.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.Common.ConfigOptions;
using SmartPackageHub.HubManagement.Api.Models;
using SmartPackageHub.HubManagement.Infrastructure;
using Microsoft.Extensions.Options;

namespace SmartPackageHub.HubManagement.Api.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/data-erasure/requests")]
public sealed class ResidentErasureController : ControllerBase
{
    private readonly HubDbContext _db;
    private readonly ResidentSessionStore _residentSessions;
    private readonly ResidentSupportOptions _supportOptions;

    public ResidentErasureController(
        HubDbContext db,
        ResidentSessionStore residentSessions,
        IOptions<ResidentSupportOptions> supportOptions)
    {
        _db = db;
        _residentSessions = residentSessions;
        ArgumentNullException.ThrowIfNull(supportOptions);
        _supportOptions = supportOptions.Value;
    }

    [HttpPost]
    [MapToApiVersion(ApiVersions.V2)]
    public async Task<ActionResult> CreateRequest([FromBody] CreateErasureRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Confirmed != true)
            return BadRequest(new { message = "Confirm that you want SPH to erase your personal data." });
        if (string.IsNullOrWhiteSpace(body.Subject) || string.IsNullOrWhiteSpace(body.Message))
            return BadRequest(new { message = "A support request subject and message are required." });
        if (!TryBearer(out var token)) return Unauthorized(new { message = "Resident sign-in required." });
        var session = await _residentSessions.GetSessionAsync(token, ct).ConfigureAwait(false);
        if (session is null) return Unauthorized(new { message = "Resident sign-in required." });
        var resident = await _db.Residents.SingleOrDefaultAsync(x => x.Id == session.ResidentId, ct).ConfigureAwait(false);
        if (resident is null) return NotFound(new { message = "Resident record was not found." });
        var society = await _db.Societies.SingleOrDefaultAsync(x => x.Id == resident.SocietyId, ct).ConfigureAwait(false);
        if (society is null) return NotFound(new { message = "Society was not found." });

        var existing = await _db.ResidentErasureRequests
            .Where(x => x.ResidentId == resident.Id &&
                (x.Status == "Awaiting society approval" || x.Status == "Processing" || x.Status == "Retention" || x.Status == "Completed"))
            .OrderByDescending(x => x.RequestedAtUtc).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (existing is not null)
        {
            var existingTicket = existing.SupportRequestId.HasValue
                ? await _db.SupportRequests.SingleOrDefaultAsync(x => x.Id == existing.SupportRequestId.Value, ct).ConfigureAwait(false)
                : null;
            return Ok(ResidentErasureOperations.ToDto(existing, existingTicket, alreadyExists: true));
        }

        var approvalRequired = resident.IsActive && resident.IsMember && society.OnboardedAtUtc.HasValue && !society.IsOffboarded;
        string? reason = null;
        if (!approvalRequired)
            reason = !resident.IsMember || !resident.IsActive
                ? "Resident already removed from society"
                : "Society is not live or has been offboarded";

        var request = ResidentErasureRequest.Create(resident.Id, resident.SocietyId, approvalRequired, reason);
        SupportRequest supportTicket;
        try
        {
            supportTicket = CreateSupportTicket(resident, body);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        request.LinkSupportRequest(supportTicket.Id);
        _db.SupportRequests.Add(supportTicket);
        _db.ResidentErasureRequests.Add(request);
        AuditSupportTicket(resident, supportTicket, request);
        _db.AuditLogs.Add(AuditLog.Create(resident.SocietyId, resident.UserId, nameof(ResidentErasureRequest), request.Id,
            "ResidentErasureRequested", DateTime.UtcNow, JsonSerializer.Serialize(new { request.Status, approvalRequired, reason, supportRequestId = supportTicket.Id, supportTicketReference = supportTicket.ReferenceCode })));
        if (!approvalRequired)
            await ResidentErasureOperations.BeginRetentionAsync(_db, resident, request, ct).ConfigureAwait(false);
        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Ok(ResidentErasureOperations.ToDto(request, supportTicket));
    }

    private SupportRequest CreateSupportTicket(Resident resident, CreateErasureRequest body) => SupportRequest.Create(
        resident.SocietyId,
        resident.Id,
        body.Subject!,
        "Delete account and data",
        body.Urgency ?? "Normal",
        body.Message!,
        string.IsNullOrWhiteSpace(_supportOptions.SupportEmail) ? "hello@byonverse.com" : _supportOptions.SupportEmail,
        resident.FullName,
        resident.PhoneNumber,
        resident.TowerWing,
        resident.Unit?.Value);

    private void AuditSupportTicket(Resident resident, SupportRequest ticket, ResidentErasureRequest request) =>
        _db.AuditLogs.Add(AuditLog.Create(resident.SocietyId, resident.UserId, nameof(SupportRequest), ticket.Id,
            "SupportRequested", DateTime.UtcNow, JsonSerializer.Serialize(new
            {
                reference = ticket.ReferenceCode,
                subject = ticket.Subject,
                category = ticket.Topic,
                urgency = ticket.Urgency,
                erasureRequestId = request.Id,
            })));

    [HttpGet("mine")]
    [MapToApiVersion(ApiVersions.V2)]
    public async Task<ActionResult> GetMine(CancellationToken ct)
    {
        if (!TryBearer(out var token)) return Unauthorized();
        var session = await _residentSessions.GetSessionAsync(token, ct).ConfigureAwait(false);
        if (session is null) return Unauthorized();
        var rows = await _db.ResidentErasureRequests.AsNoTracking().Where(x => x.ResidentId == session.ResidentId)
            .OrderByDescending(x => x.RequestedAtUtc).Select(x => new
            {
                x.Id, x.Status, x.SocietyApprovalRequired, x.ExemptionReason, x.RequestedAtUtc,
                x.DecisionReason, x.SlaPausedAtUtc, x.SlaResumedAtUtc, x.RetentionStartedAtUtc, x.RetentionEndsAtUtc, x.CompletedAtUtc,
            }).ToListAsync(ct).ConfigureAwait(false);
        return Ok(rows);
    }

    private bool TryBearer(out string token)
    {
        var header = Request.Headers.Authorization.ToString();
        token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..].Trim() : "";
        return token.Length > 0;
    }
}
