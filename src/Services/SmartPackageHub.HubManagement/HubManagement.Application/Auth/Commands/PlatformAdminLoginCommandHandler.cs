using System.Security.Cryptography;
using System.Text;
using HubManagement.Application.Auth.DTOs;
using HubManagement.Application.Auth.Services;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.EntityFrameworkCore;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Auth.Commands
{
    public sealed class PlatformAdminLoginCommandHandler
        : CreateCommandHandler<PlatformAdminLoginCommand, PlatformAdminLoginResult>
    {
        private readonly IRepository<User> _users;
        private readonly IRepository<UserSociety> _userSocieties;
        private readonly PlatformAdminSessionStore _sessions;
        private readonly SocietyAccessService _societyAccess;

        public PlatformAdminLoginCommandHandler(
            IRepository<User> users,
            IRepository<UserSociety> userSocieties,
            PlatformAdminSessionStore sessions,
            SocietyAccessService societyAccess,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _users = users;
            _userSocieties = userSocieties;
            _sessions = sessions;
            _societyAccess = societyAccess;
        }

        public override Task<PlatformAdminLoginResult> Handle(
            PlatformAdminLoginCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Task.FromResult(Fail("Username and password are required."));
            }

            var username = request.Username.Trim();
            var password = request.Password.Trim();
            var usernamePattern = EscapeLike(username);
            var user = _users.GetAll()
                .FirstOrDefault(item => EF.Functions.ILike(item.Username, usernamePattern));

            // Valid Staff credentials → explicit Admin Portal denial (not generic invalid login).
            if (user is not null &&
                string.Equals(user.Status, "Active", StringComparison.OrdinalIgnoreCase) &&
                user.Role.Type == RoleType.Staff &&
                PasswordHasher.Verify(password, user.PasswordHash))
            {
                return Task.FromResult(FailStaff());
            }

            // PlatformAdmin or society Admin only. Resident/Courier rejected as invalid login.
            if (user is null ||
                !string.Equals(user.Status, "Active", StringComparison.OrdinalIgnoreCase) ||
                user.Role.Type is not (RoleType.Admin or RoleType.PlatformAdmin) ||
                !PasswordHasher.Verify(password, user.PasswordHash))
            {
                return Task.FromResult(Fail("Invalid username or password."));
            }

            var linkedSocietyIds = _userSocieties.GetAll()
                .Where(link => link.UserId == user.Id)
                .Select(link => link.SocietyId)
                .Distinct()
                .ToList();

            var isPlatformAdmin = user.Role.Type == RoleType.PlatformAdmin;
            var societyIds = isPlatformAdmin
                ? linkedSocietyIds
                : _societyAccess.FilterLiveSocietyIds(linkedSocietyIds).ToList();

            if (!isPlatformAdmin && linkedSocietyIds.Count == 0)
            {
                return Task.FromResult(Fail(
                    "This society admin is not linked to any society. Contact a platform admin."));
            }

            if (!isPlatformAdmin && societyIds.Count == 0)
            {
                return Task.FromResult(Fail(SocietyAccessService.BlockedMessage));
            }

            var email = user.ContactInfo?.Email ?? string.Empty;
            var roleName = user.Role.Type.ToString();
            var sessionToken = AuthTokenFactory.CreateOpaqueToken();
            _sessions.SetSession(
                sessionToken,
                new PlatformAdminSession(
                    user.Id,
                    user.Username,
                    email,
                    roleName,
                    societyIds));

            return Task.FromResult(new PlatformAdminLoginResult(
                true,
                false,
                null,
                string.IsNullOrWhiteSpace(email) ? null : MaskEmail(email),
                null,
                sessionToken,
                "Signed in.",
                roleName,
                user.Username,
                societyIds));
        }

        /// <summary>Shared by password-reset email code verification.</summary>
        internal static string HashCode(string code)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(code));
            return Convert.ToHexString(bytes);
        }

        private static PlatformAdminLoginResult Fail(string message) =>
            new(false, false, null, null, null, null, message);

        private static PlatformAdminLoginResult FailStaff() =>
            new(
                false,
                false,
                null,
                null,
                null,
                null,
                "Your account role is Staff. Admin Portal is for Platform Admin and Society Admin only. Continue in Staff App for intake, shelves, and handover.",
                RoleType.Staff.ToString());

        private static string EscapeLike(string value) =>
            value.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);

        private static string MaskEmail(string email)
        {
            var at = email.IndexOf('@', StringComparison.Ordinal);
            if (at <= 1)
                return "***";
            return $"{email[0]}***{email[(at - 1)..]}";
        }
    }
}
