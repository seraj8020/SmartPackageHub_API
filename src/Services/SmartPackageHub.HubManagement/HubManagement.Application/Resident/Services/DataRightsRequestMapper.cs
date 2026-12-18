using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.HubResidents.Services
{
    public static class DataRightsRequestMapper
    {
        public static DataSubjectRightsRequestDto ToDto(
            DataSubjectRightsRequest request,
            Resident? resident = null)
        {
            ArgumentNullException.ThrowIfNull(request);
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
                StartedAtUtc = request.StartedAtUtc,
                CompletedAtUtc = request.CompletedAtUtc,
                SlaDueAtUtc = request.SlaDueAtUtc,
                SlaPaused = request.IsSlaPaused,
                SlaRemainingMinutes = request.SlaRemainingMinutes(),
                SlaPausedTotalMinutes = request.SlaPausedTotalMinutes,
                SlaPausedAtUtc = request.SlaPausedAtUtc,
                SlaResumedAtUtc = request.SlaResumedAtUtc,
                DecidedByUserId = request.DecidedByUserId,
                DecidedAtUtc = request.DecidedAtUtc,
                DecisionNote = request.DecisionNote,
                AdminNotes = request.AdminNotes,
                LinkedErasureRequestId = request.LinkedErasureRequestId,
                ResidentName = resident?.FullName,
                ResidentPhone = resident?.PhoneNumber,
            };
        }
    }
}
