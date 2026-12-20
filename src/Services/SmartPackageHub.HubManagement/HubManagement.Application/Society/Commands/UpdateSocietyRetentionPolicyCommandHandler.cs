using HubManagement.Application.Societies.DTOs;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Societies.Commands
{
    public sealed class UpdateSocietyRetentionPolicyCommandHandler
        : UpdateCommandHandler<UpdateSocietyRetentionPolicyCommand, SocietyCommandResult>
    {
        private static readonly Action<ILogger, Guid, int, string, Exception?> LogUpdated =
            LoggerMessage.Define<Guid, int, string>(
                LogLevel.Information,
                new EventId(1, nameof(UpdateSocietyRetentionPolicyCommandHandler)),
                "Updated society {SocietyId} delivered retention to {Months} months / {Action}");

        private readonly IRepository<Society> _societies;
        private readonly SocietiesListCache _societiesCache;
        private readonly ILogger<UpdateSocietyRetentionPolicyCommandHandler> _logger;

        public UpdateSocietyRetentionPolicyCommandHandler(
            IRepository<Society> societies,
            SocietiesListCache societiesCache,
            ILogger<UpdateSocietyRetentionPolicyCommandHandler> logger,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _societies = societies;
            _societiesCache = societiesCache;
            _logger = logger;
        }

        public override async Task<SocietyCommandResult> Handle(
            UpdateSocietyRetentionPolicyCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var society = await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false);
            if (society is null)
                return new SocietyCommandResult(false, false, "Society was not found.", null);

            try
            {
                society.ConfigureDeliveredPackageRetention(
                    request.DeliveredPackageRetentionMonths,
                    request.DeliveredPackagePostRetentionAction);
            }
            catch (ArgumentException ex)
            {
                return new SocietyCommandResult(true, false, ex.Message, null);
            }

            await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            _societiesCache.Invalidate();
            LogUpdated(
                _logger,
                society.Id,
                society.DeliveredPackageRetentionMonths,
                society.DeliveredPackagePostRetentionAction,
                null);
            return new SocietyCommandResult(true, true, "Retention policy updated.", SocietyDetailsDto.From(society));
        }
    }
}
