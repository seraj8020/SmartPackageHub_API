using System.Text.Json;
using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.HubResidents.Services
{
    public static class ResidentAccessExportBuilder
    {
        public static string Build(Resident resident, Society? society, DataSubjectRightsRequest request)
        {
            ArgumentNullException.ThrowIfNull(resident);
            ArgumentNullException.ThrowIfNull(request);
            return JsonSerializer.Serialize(new
            {
                generatedAtUtc = DateTime.UtcNow,
                requestId = request.Id,
                resident = new
                {
                    resident.Id,
                    resident.FullName,
                    resident.PhoneNumber,
                    resident.TowerWing,
                    flatNumber = resident.Unit?.Value,
                    resident.IsActive,
                    resident.IsMember,
                    resident.SocietyId,
                },
                society = society is null
                    ? null
                    : new
                    {
                        society.Id,
                        society.Name,
                    },
            });
        }
    }
}
