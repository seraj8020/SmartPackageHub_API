using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Messaging.Guards;

namespace HubManagement.Application.HubResidents.Services
{
    /// <summary>
    /// Shared create path for mobile self-registration and admin CSV import.
    /// Creates Resident-role User (no password) + Resident profile when <paramref name="userId"/> is empty.
    /// </summary>
    internal static class ResidentProvisioner
    {
        public static async Task<AddResidentResult> ProvisionAsync(
            IRepository<Resident> residents,
            IRepository<User> users,
            IUnitOfWork unitOfWork,
            Guid societyId,
            Guid userId,
            string fullName,
            string phoneNo,
            string towerWing,
            string flatNumber,
            bool isMember,
            Uri? picUrl,
            bool isActive,
            CancellationToken cancellationToken,
            IRepository<ConsentLog>? consentLogs = null,
            ConsentLog? consentLog = null,
            IRepository<Society>? societies = null)
        {
            if (societyId == Guid.Empty)
                return new AddResidentResult(false, false, null, "Society is required.");

            if (societies is not null)
            {
                var society = await societies.GetByIdAsync(societyId).ConfigureAwait(false);
                if (society is null)
                    return new AddResidentResult(false, false, null, "Selected society was not found.");
            }

            if (!PhoneNumberGuard.TryNormalizeIndiaMobile(phoneNo, out var phone))
                return new AddResidentResult(false, false, null, "Enter a valid 10-digit mobile number.");

            var duplicate = residents.GetAll().AsEnumerable().Any(resident =>
                resident.SocietyId == societyId &&
                PhoneNumberGuard.TryNormalizeIndiaMobile(resident.PhoneNumber, out var stored) &&
                string.Equals(stored, phone, StringComparison.Ordinal));

            if (duplicate)
            {
                return new AddResidentResult(
                    false,
                    true,
                    null,
                    "A resident with this mobile number is already registered in this society.");
            }

            try
            {
                var resolvedUserId = userId;
                if (resolvedUserId == Guid.Empty)
                {
                    var email = $"{phone}@resident.smartpackagehub.local";
                    var username = $"resident-{phone}";
                    // Prefer server-side filter so owned Email is included (avoids missing duplicates → DB unique errors).
                    var emailTaken = await users.GetAll().AnyAsync(
                        user =>
                            user.Username == username ||
                            (user.ContactInfo != null && user.ContactInfo.Email == email),
                        cancellationToken).ConfigureAwait(false);
                    if (emailTaken)
                    {
                        return new AddResidentResult(
                            false,
                            true,
                            null,
                            "An account with this mobile number already exists.");
                    }

                    var user = User.Create(
                        username,
                        ContactInfo.Create(email),
                        Role.Create(RoleType.Resident),
                        "Active",
                        passwordHash: null,
                        phoneNumber: phone);
                    user.LinkToSociety(societyId);
                    users.Insert(user);
                    resolvedUserId = user.Id;
                }
                else
                {
                    var existingUser = await users.GetByIdAsync(resolvedUserId).ConfigureAwait(false);
                    if (existingUser is null)
                    {
                        return new AddResidentResult(
                            false,
                            false,
                            null,
                            "Society and user are required.");
                    }
                }

                var resident = Resident.Create(
                    societyId,
                    resolvedUserId,
                    fullName,
                    phone,
                    towerWing,
                    flatNumber,
                    isMember,
                    picUrl,
                    isActive);
                residents.Insert(resident);

                // Persist principal rows first so ConsentLogs FK always sees the resident row.
                await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

                if (consentLog is not null)
                {
                    if (consentLogs is null)
                        throw new InvalidOperationException("Consent log repository is required when recording consent.");

                    var acceptedAt = consentLog.AcceptedAtUtc.Kind == DateTimeKind.Utc
                        ? consentLog.AcceptedAtUtc
                        : DateTime.SpecifyKind(consentLog.AcceptedAtUtc, DateTimeKind.Utc);

                    var recorded = ConsentLog.Create(
                        resident.Id,
                        resolvedUserId,
                        societyId,
                        acceptedAt,
                        consentLog.Channel,
                        consentLog.NoticeVersion,
                        consentLog.PolicyVersion,
                        consentLog.CoreServiceAccepted,
                        consentLog.MarketingAccepted,
                        consentLog.AnalyticsAccepted,
                        consentLog.Action);
                    consentLogs.Insert(recorded);
                    await unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
                }

                return new AddResidentResult(true, false, resident.Id, "Resident registered.");
            }
            catch (ArgumentException ex)
            {
                return new AddResidentResult(false, false, null, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return new AddResidentResult(false, false, null, ex.Message);
            }
            catch (DbUpdateException ex)
            {
                return new AddResidentResult(
                    false,
                    IsConflict(ex),
                    null,
                    DescribeDbFailure(ex));
            }
        }

        private static bool IsConflict(DbUpdateException ex)
        {
            var text = (ex.InnerException?.Message ?? ex.Message) ?? string.Empty;
            return text.Contains("23505", StringComparison.Ordinal)
                || text.Contains("unique", StringComparison.OrdinalIgnoreCase)
                || text.Contains("duplicate", StringComparison.OrdinalIgnoreCase);
        }

        private static string DescribeDbFailure(DbUpdateException ex)
        {
            var detail = ex.InnerException?.Message ?? ex.Message;
            if (string.IsNullOrWhiteSpace(detail))
                return "Could not save the new resident account.";

            if (detail.Contains("ConsentLogs", StringComparison.OrdinalIgnoreCase)
                && (detail.Contains("does not exist", StringComparison.OrdinalIgnoreCase)
                    || detail.Contains("42P01", StringComparison.Ordinal)))
            {
                return "Consent log table is missing. Apply EF migrations (AddConsentLogs) and restart the API.";
            }

            if (detail.Contains("foreign key", StringComparison.OrdinalIgnoreCase)
                || detail.Contains("23503", StringComparison.Ordinal))
            {
                return "Registration failed because the society or linked account was not found.";
            }

            if (IsConflict(ex))
                return "An account with this mobile number already exists.";

            // Surface Postgres detail so Mobile shows the real cause instead of a generic failure.
            return detail.Length > 280 ? detail[..280] : detail;
        }
    }
}
