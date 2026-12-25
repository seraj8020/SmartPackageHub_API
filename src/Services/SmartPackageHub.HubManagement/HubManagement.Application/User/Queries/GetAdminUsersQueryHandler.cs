using AutoMapper;
using HubManagement.Application.HubUsers.DTOs;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubUsers.Queries
{
    public sealed class GetAdminUsersQueryHandler : QueryHandler<GetAdminUsersQuery, GetAdminUsersQueryResult>
    {
        private readonly IRepository<User> _users;
        private readonly IRepository<UserSociety> _userSocieties;
        private readonly IRepository<Society> _societies;
        private readonly IRepository<Resident> _residents;

        public GetAdminUsersQueryHandler(
            IMapper mapper,
            IRepository<User> users,
            IRepository<UserSociety> userSocieties,
            IRepository<Society> societies,
            IRepository<Resident> residents) : base(mapper)
        {
            _users = users;
            _userSocieties = userSocieties;
            _societies = societies;
            _residents = residents;
        }

        protected override Task<GetAdminUsersQueryResult> HandleAsync(GetAdminUsersQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!IsAdminRole(request.CallerRole))
                return Forbidden("Admin access required.");

            var isPlatformAdmin = string.Equals(request.CallerRole, "PlatformAdmin", StringComparison.OrdinalIgnoreCase);
            Guid? societyId = null;
            if (!isPlatformAdmin)
            {
                societyId = request.CallerSocietyIds.Count > 0
                    ? request.CallerSocietyIds[0]
                    : Guid.Empty;
            }

            if (!isPlatformAdmin && societyId == Guid.Empty)
                return Forbidden("No society is linked to this admin.");

            var societyNames = LoadSocietyNames();
            IReadOnlyList<UserDetailsDto> rows = request.ResidentsOnly
                ? BuildResidentRows(societyId, isPlatformAdmin, societyNames)
                : BuildStaffRows(societyId, isPlatformAdmin, societyNames);

            return Task.FromResult(new GetAdminUsersQueryResult(false, true, string.Empty, rows));
        }

        private List<UserDetailsDto> BuildStaffRows(Guid? societyId, bool isPlatformAdmin, Dictionary<Guid, string> societyNames)
        {
            // Staff lists must not load or scan resident rows. QA has tens of thousands of residents.
            var residentUsers = _residents.GetAll();
            var users = _users.GetAll()
                .Where(user => !residentUsers.Any(resident => resident.UserId == user.Id))
                .OrderBy(user => user.Username)
                .AsEnumerable()
                .ToList();

            var linksByUser = LoadLinksByUser(users.Select(user => user.Id).ToList());
            var rows = users.Select(user =>
            {
                var dto = UserDetailsDto.From(user);
                dto.SocietyIds = linksByUser.TryGetValue(user.Id, out var ids) ? ids : [];
                dto.SocietyNames = NamesFor(dto.SocietyIds, societyNames);
                return dto;
            }).ToList();

            if (!isPlatformAdmin)
                rows = rows.Where(user => user.SocietyIds.Contains(societyId!.Value)).ToList();

            return rows;
        }

        private List<UserDetailsDto> BuildResidentRows(Guid? societyId, bool isPlatformAdmin, Dictionary<Guid, string> societyNames)
        {
            IQueryable<Resident> residentQuery = _residents.GetAll();
            if (!isPlatformAdmin)
                residentQuery = residentQuery.Where(resident => resident.SocietyId == societyId);

            var residents = residentQuery.AsEnumerable().ToList();
            var userMap = LoadResidentUsers(residentQuery, isPlatformAdmin);
            return residents
                .Where(resident => userMap.ContainsKey(resident.UserId))
                .Select(resident =>
                {
                    var user = userMap[resident.UserId];
                    societyNames.TryGetValue(resident.SocietyId, out var name);
                    return new UserDetailsDto
                    {
                        Id = resident.UserId,
                        Username = resident.FullName ?? user.Username,
                        Email = user.ContactInfo?.Email ?? string.Empty,
                        PhoneNumber = resident.PhoneNumber,
                        Role = "Resident",
                        Status = resident.IsActive ? "Active" : "Not Active",
                        SocietyIds = new[] { resident.SocietyId },
                        SocietyNames = name is null
                            ? Array.Empty<string>()
                            : new[] { name },
                        TowerWing = resident.TowerWing,
                        UnitNumber = resident.Unit?.Value ?? string.Empty,
                        IsMember = resident.IsMember
                    };
                })
                .ToList();
        }

        private Dictionary<Guid, User> LoadResidentUsers(IQueryable<Resident> residentQuery, bool isPlatformAdmin)
        {
            IQueryable<User> userQuery = _users.GetAll();
            if (!isPlatformAdmin)
            {
                var residentUserIds = residentQuery.Select(resident => resident.UserId);
                userQuery = userQuery.Where(user => residentUserIds.Contains(user.Id));
            }

            return userQuery.AsEnumerable().ToDictionary(user => user.Id, user => user);
        }

        private Dictionary<Guid, List<Guid>> LoadLinksByUser(List<Guid> userIds)
        {
            if (userIds.Count == 0)
                return [];

            return _userSocieties.GetAll()
                .Where(link => userIds.Contains(link.UserId))
                .AsEnumerable()
                .GroupBy(link => link.UserId)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(link => link.SocietyId).Distinct().ToList());
        }

        private Dictionary<Guid, string> LoadSocietyNames() =>
            _societies.GetAll().AsEnumerable().ToDictionary(society => society.Id, society => society.Name);

        private static List<string> NamesFor(IReadOnlyCollection<Guid> societyIds, Dictionary<Guid, string> societyNames) =>
            societyIds.Where(societyNames.ContainsKey).Select(id => societyNames[id]).ToList();

        private static bool IsAdminRole(string role) =>
            string.Equals(role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);

        private static Task<GetAdminUsersQueryResult> Forbidden(string message) =>
            Task.FromResult(new GetAdminUsersQueryResult(true, false, message, Array.Empty<UserDetailsDto>()));
    }
}
