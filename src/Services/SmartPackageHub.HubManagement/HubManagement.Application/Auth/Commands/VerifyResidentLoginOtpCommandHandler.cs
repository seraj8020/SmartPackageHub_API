using System.Security.Cryptography;
using System.Text;
using HubManagement.Application.Auth.DTOs;
using HubManagement.Application.Auth.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Messaging.Guards;

namespace HubManagement.Application.Auth.Commands
{
    public sealed class VerifyResidentLoginOtpCommandHandler
        : CreateCommandHandler<VerifyResidentLoginOtpCommand, ResidentLoginResult>
    {
        private static readonly Action<ILogger, Guid, Exception?> LogSessionStoreFailed =
            LoggerMessage.Define<Guid>(
                LogLevel.Warning,
                new EventId(1, nameof(VerifyResidentLoginOtpCommandHandler)),
                "Could not store resident session for {ResidentId}; sign-in continues");

        private readonly IRepository<Resident> _residents;
        private readonly IMemoryCache _cache;
        private readonly ResidentSessionStore _residentSessions;
        private readonly ResidentConsentService _consent;
        private readonly ILogger<VerifyResidentLoginOtpCommandHandler> _logger;
        private readonly SocietyAccessService _societyAccess;

        public VerifyResidentLoginOtpCommandHandler(
            IRepository<Resident> residents,
            IMemoryCache cache,
            ResidentSessionStore residentSessions,
            ResidentConsentService consent,
            ILogger<VerifyResidentLoginOtpCommandHandler> logger,
            SocietyAccessService societyAccess,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _residents = residents;
            _cache = cache;
            _residentSessions = residentSessions;
            _consent = consent;
            _logger = logger;
            _societyAccess = societyAccess;
        }

        public override async Task<ResidentLoginResult> Handle(
            VerifyResidentLoginOtpCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!PhoneNumberGuard.TryNormalizeIndiaMobile(request.PhoneNumber, out var phone))
            {
                return Fail(false, "Enter a valid 10-digit mobile number.");
            }

            if (string.IsNullOrWhiteSpace(request.Otp) || request.Otp.Trim().Length != 6)
            {
                return Fail(false, "Enter the complete 6-digit code.");
            }

            var resident = _residents.GetAll().AsEnumerable()
                .FirstOrDefault(item =>
                    item.IsActive &&
                    PhoneNumberGuard.TryNormalizeIndiaMobile(item.PhoneNumber, out var stored) &&
                    string.Equals(stored, phone, StringComparison.Ordinal));

            if (resident is null)
            {
                return Fail(true, "This mobile number is not registered. Please register first.");
            }

            if (_societyAccess.IsAccessBlocked(resident.SocietyId))
            {
                return Fail(false, SocietyAccessService.BlockedMessage);
            }

            var cacheKey = RequestResidentLoginOtpCommandHandler.CacheKey(resident.Id);
            if (!_cache.TryGetValue<string>(cacheKey, out var expectedOtp) ||
                string.IsNullOrEmpty(expectedOtp) ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expectedOtp),
                    Encoding.UTF8.GetBytes(request.Otp.Trim())))
            {
                return Fail(
                    false,
                    "That code is not correct or has expired. Please request a new one.");
            }

            _cache.Remove(cacheKey);
            var status = await _consent.GetStatusAsync(resident.Id, cancellationToken)
                .ConfigureAwait(false);
            var result = new ResidentLoginResult(
                true,
                false,
                AuthTokenFactory.CreateOpaqueToken(),
                resident.Id,
                resident.SocietyId,
                resident.FullName,
                phone,
                resident.TowerWing,
                resident.Unit?.Value,
                "Resident",
                "Signed in.",
                status.ConsentRequired);
            try
            {
                await _residentSessions.ClearRevocationAsync(resident.Id, cancellationToken)
                    .ConfigureAwait(false);
                await _residentSessions.SetSessionAsync(
                    result.Token!,
                    new ResidentSession(resident.Id),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogSessionStoreFailed(_logger, resident.Id, ex);
            }

            return result;
        }

        private static ResidentLoginResult Fail(bool notFound, string message) =>
            new(false, notFound, null, null, null, null, null, null, null, "Resident", message);
    }
}
