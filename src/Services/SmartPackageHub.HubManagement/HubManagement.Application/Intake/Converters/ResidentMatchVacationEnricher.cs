using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Intake.DTOs;
using HubManagement.Application.Intake.Services;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Intake.Converters
{
    internal static class ResidentMatchVacationEnricher
    {
        public static async Task AttachActiveHoldsAsync(
            IList<ResidentMatchDto> matches,
            IRepository<VacationHold>? vacationHolds,
            DateTime nowUtc)
        {
            if (vacationHolds is null || matches.Count == 0)
                return;

            var ids = matches.Select(match => match.Id).Distinct().ToList();
            var coveringByResident = await VacationHoldLookup
                .FindCoveringByResidentsAsync(vacationHolds, ids, nowUtc)
                .ConfigureAwait(false);

            foreach (var match in matches)
            {
                if (!coveringByResident.TryGetValue(match.Id, out var hold))
                    continue;

                match.ActiveVacationHold = new ActiveVacationHoldDto
                {
                    FromDate = hold.FromDate,
                    ToDate = hold.ToDate,
                    RemainingDays = VacationHoldReturnWindowGuard.CalculateRemainingDays(hold, nowUtc),
                };
            }
        }
    }
}
