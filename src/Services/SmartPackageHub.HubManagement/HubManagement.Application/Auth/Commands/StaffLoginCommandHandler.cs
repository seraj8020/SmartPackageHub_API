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
    public sealed class StaffLoginCommandHandler
        : CreateCommandHandler<StaffLoginCommand, StaffLoginResult>
    {
        private readonly IRepository<User> _users;
        private readonly IRepository<UserSociety> _userSocieties;
        private readonly StaffSessionStore _sessions;
        private readonly SocietyAccessService _societyAccess;

        public StaffLoginCommandHandler(
            IRepository<User> users,
            IRepository<UserSociety> userSocieties,
            StaffSessionStore sessions,
            SocietyAccessService societyAccess,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _users = users;
            _userSocieties = userSocieties;
            _sessions = sessions;
            _societyAccess = societyAccess;
        }

        public override Task<StaffLoginResult> Handle(
            StaffLoginCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Task.FromResult(new StaffLoginResult(
                    false, null, null, null, null, Array.Empty<Guid>(), null,
                    "Username and password are required."));
            }

            var username = request.Username.Trim();
            var usernamePattern = EscapeLike(username);
            var user = _users.GetAll()
                .FirstOrDefault(item => EF.Functions.ILike(item.Username, usernamePattern));

            if (user is null ||
                !string.Equals(user.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new StaffLoginResult(
                    false, null, null, null, null, Array.Empty<Guid>(), null,
                    "Invalid username or password."));
            }

            var role = user.Role.Type;
            if (role is not (RoleType.Staff or RoleType.Admin or RoleType.Courier))
            {
                return Task.FromResult(new StaffLoginResult(
                    false, null, null, null, null, Array.Empty<Guid>(), null,
                    "This account cannot sign in on the staff app. Use resident mobile OTP login."));
            }

            if (!PasswordHasher.Verify(request.Password, user.PasswordHash))
            {
                return Task.FromResult(new StaffLoginResult(
                    false, null, null, null, null, Array.Empty<Guid>(), null,
                    "Invalid username or password."));
            }

            var linkedSocietyIds = _userSocieties.GetAll()
                .Where(link => link.UserId == user.Id)
                .Select(link => link.SocietyId)
                .Distinct()
                .ToList();
            var societyIds = _societyAccess.FilterLiveSocietyIds(linkedSocietyIds).ToList();

            if (linkedSocietyIds.Count > 0 && societyIds.Count == 0)
            {
                return Task.FromResult(new StaffLoginResult(
                    false, null, null, null, null, Array.Empty<Guid>(), null,
                    SocietyAccessService.BlockedMessage));
            }

            var token = AuthTokenFactory.CreateOpaqueToken();
            return CreateSessionResultAsync(token, user.Id, user.Username, role.ToString(), societyIds, cancellationToken);
        }        private async Task<StaffLoginResult> CreateSessionResultAsync(
            string token,
            Guid userId,
            string username,
            string role,
            List<Guid> societyIds,
            CancellationToken cancellationToken)
        {
            await _sessions.SetSessionAsync(
                token,
                new StaffSession(userId, role, societyIds),
                cancellationToken).ConfigureAwait(false);
            return new StaffLoginResult(
                true,
                token,
                userId,
                username,
                role,
                societyIds,
                societyIds.Count > 0 ? societyIds[0] : null,
                "Signed in.");
        }

        private static string EscapeLike(string value) =>
            value.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
    }
}
