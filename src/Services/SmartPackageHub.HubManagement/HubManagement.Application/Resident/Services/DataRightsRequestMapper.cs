using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.HubResidents.Services
{
    public static class DataRightsRequestMapper
    {
        public static DataSubjectRightsRequestDto ToDto(
            DataSubjectRightsRequest request,
            Resident? resident) =>
            ToDto(request, new DataRightsMapContext { Resident = resident });

        public static DataSubjectRightsRequestDto ToDto(
            DataSubjectRightsRequest request,
            DataRightsMapContext? context = null)
        {
            ArgumentNullException.ThrowIfNull(request);
            context ??= new DataRightsMapContext();
            var now = context.NowUtc ?? DateTime.UtcNow;
            var acknowledgeDays = Math.Clamp(context.AcknowledgeBusinessDays, 1, 30);
            var fulfilDays = Math.Clamp(context.FulfilDays, 1, 365);
            var acknowledgeDue = request.AcknowledgeDueAtUtc
                ?? SupportSlaClock.AddBusinessDays(request.RequestedAtUtc, acknowledgeDays, context.TimeZoneId);
            var acknowledgedAt = request.AcknowledgedAtUtc ?? request.StartedAtUtc;
            var acknowledgementOverdue = !acknowledgedAt.HasValue
                && request.Status is not (DataSubjectRightsRequest.StatusDone or DataSubjectRightsRequest.StatusRejected)
                && now > acknowledgeDue;
            var fulfilmentOverdue = request.Status is not (DataSubjectRightsRequest.StatusDone or DataSubjectRightsRequest.StatusRejected)
                && !request.IsSlaPaused
                && now > request.SlaDueAtUtc;

            return new DataSubjectRightsRequestDto
            {
                Id = request.Id,
                ResidentId = request.ResidentId,
                SocietyId = request.SocietyId,
                RequestType = request.RequestType,
                Status = request.Status,
                Detail = request.Detail,
                RequestPayloadJson = request.RequestPayloadJson,
                RequestedAtUtc = request.RequestedAtUtc,
                ReceivedAtUtc = request.RequestedAtUtc,
                AcknowledgeDueAtUtc = acknowledgeDue,
                AcknowledgedAtUtc = acknowledgedAt,
                StartedAtUtc = request.StartedAtUtc,
                CompletedAtUtc = request.CompletedAtUtc,
                SlaDueAtUtc = request.SlaDueAtUtc,
                DueByUtc = request.SlaDueAtUtc,
                SlaPaused = request.IsSlaPaused,
                SlaRemainingMinutes = request.SlaRemainingMinutes(now),
                SlaPausedTotalMinutes = request.SlaPausedTotalMinutes,
                SlaPausedAtUtc = request.SlaPausedAtUtc,
                SlaResumedAtUtc = request.SlaResumedAtUtc,
                DecidedByUserId = request.DecidedByUserId,
                DecidedAtUtc = request.DecidedAtUtc,
                DecisionNote = request.DecisionNote,
                Outcome = request.Outcome ?? InferOutcome(request),
                AdminNotes = request.AdminNotes,
                LinkedErasureRequestId = request.LinkedErasureRequestId,
                ResidentName = context.Resident?.FullName,
                ResidentPhone = context.Resident?.PhoneNumber,
                SocietyName = context.SocietyName,
                AcknowledgementOverdue = acknowledgementOverdue,
                FulfilmentOverdue = fulfilmentOverdue,
                Overdue = acknowledgementOverdue || fulfilmentOverdue,
                AcknowledgeTarget = $"{acknowledgeDays} business days",
                FulfilTarget = $"{fulfilDays} calendar days",
                AccessExportJson = context.IncludeAccessExport ? request.AccessExportJson : null,
                AccessExportGeneratedAtUtc = request.AccessExportGeneratedAtUtc,
            };
        }

        private static string? InferOutcome(DataSubjectRightsRequest request)
        {
            if (string.Equals(request.Status, DataSubjectRightsRequest.StatusRejected, StringComparison.Ordinal))
                return DataSubjectRightsRequest.OutcomeRejected;
            if (!string.Equals(request.Status, DataSubjectRightsRequest.StatusDone, StringComparison.Ordinal))
                return null;
            if (string.Equals(request.RequestType, DataSubjectRightsRequest.TypeAccess, StringComparison.Ordinal))
                return DataSubjectRightsRequest.OutcomeExportDelivered;
            if (string.Equals(request.RequestType, DataSubjectRightsRequest.TypeErasure, StringComparison.Ordinal))
                return DataSubjectRightsRequest.OutcomeErased;
            return DataSubjectRightsRequest.OutcomeCorrected;
        }
    }
}
