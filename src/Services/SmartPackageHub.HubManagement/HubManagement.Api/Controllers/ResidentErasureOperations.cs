using HubManagement.Core.Hubs.Entities;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.HubManagement.Infrastructure;

namespace SmartPackageHub.HubManagement.Api.Controllers;

internal static class ResidentErasureOperations
{
    public static async Task BeginRetentionAsync(
        HubDbContext db,
        Resident resident,
        ResidentErasureRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == resident.UserId, cancellationToken).ConfigureAwait(false);
        resident.LockForErasureRetention();
        user?.LockResidentAccountForErasureRetention();
        request.StartRetention();
        db.AuditLogs.Add(AuditLog.Create(resident.SocietyId, user?.Id ?? resident.UserId, nameof(ResidentErasureRequest), request.Id,
            "ResidentErasureRetentionStarted", DateTime.UtcNow, "Resident access disabled; data retained for 60 days before purge."));
    }

    public static async Task EraseResidentDataAsync(
        HubDbContext db,
        Resident resident,
        ResidentErasureRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == resident.UserId, cancellationToken).ConfigureAwait(false);
        resident.ErasePersonalData();
        user?.EraseResidentPersonalData();
        foreach (var package in await db.Packages.Where(x => x.ResidentId == resident.Id).ToListAsync(cancellationToken).ConfigureAwait(false))
            package.EraseRecipientPersonalData();
        var support = await db.SupportRequests.Where(x => x.ResidentId == resident.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.SupportRequests.RemoveRange(support);
        request.Complete();
        db.AuditLogs.Add(AuditLog.Create(resident.SocietyId, user?.Id ?? resident.UserId, nameof(ResidentErasureRequest), request.Id,
            "ResidentErasureCompleted", DateTime.UtcNow, "60-day retention ended; resident profile and directly linked package recipient fields anonymized and support requests deleted."));
    }

    public static object ToDto(ResidentErasureRequest request, SupportRequest? supportRequest = null, bool alreadyExists = false) => new
    {
        AlreadyExists = alreadyExists,
        request.Id, request.ResidentId, request.SocietyId, request.Status, request.SocietyApprovalRequired,
        request.ExemptionReason, request.RequestedAtUtc, request.ApprovalDecidedAtUtc, request.DecisionReason,
        request.SlaPausedAtUtc, request.SlaResumedAtUtc, request.RetentionStartedAtUtc, request.RetentionEndsAtUtc, request.CompletedAtUtc,
        SupportTicket = supportRequest is null ? null : new
        {
            supportRequest.Id, supportRequest.ReferenceCode, supportRequest.Subject, Category = supportRequest.Topic,
            supportRequest.Urgency, supportRequest.Message, supportRequest.Status, supportRequest.RequestedAtUtc,
        },
    };
}
