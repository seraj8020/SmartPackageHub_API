using HubManagement.Core.Hubs.Entities;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SocietyDetailsDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Street { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string ZipCode { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string? ContactEmail { get; set; }
        public string? Phone { get; set; }
        public DateTime? OnboardedAtUtc { get; set; }
        public int DeliveredPackageRetentionMonths { get; set; } = 24;
        public string DeliveredPackagePostRetentionAction { get; set; } = "Anonymise";
        public DateTime? OffboardedAtUtc { get; set; }
        public int OffboardCoolOffDays { get; set; } = 60;
        public Guid? ExportPackId { get; set; }
        public DateTime? ExportGeneratedAtUtc { get; set; }
        public DateTime? CoolOffStartedAtUtc { get; set; }
        public DateTime? CoolOffEndsAtUtc { get; set; }
        public DateTime? WipedAtUtc { get; set; }
        public string OffboardPhase { get; set; } = "Live";
        public bool IsAccessBlocked { get; set; }

        public static SocietyDetailsDto From(Society society)
        {
            ArgumentNullException.ThrowIfNull(society);
            var street = society.Address.Street;
            var city = society.Address.City;
            var state = society.Address.State;
            var zipCode = society.Address.ZipCode;
            var country = society.Address.Country;

            return new SocietyDetailsDto
            {
                Id = society.Id,
                Name = society.Name,
                Street = street,
                City = city,
                State = state,
                ZipCode = zipCode,
                Country = country,
                Address = string.Join(", ", new[] { street, city, state, zipCode, country }.Where(part => !string.IsNullOrWhiteSpace(part))),
                ContactEmail = society.ContactEmail,
                Phone = society.Phone,
                OnboardedAtUtc = society.OnboardedAtUtc,
                DeliveredPackageRetentionMonths = society.DeliveredPackageRetentionMonths,
                DeliveredPackagePostRetentionAction = society.DeliveredPackagePostRetentionAction,
                OffboardedAtUtc = society.OffboardedAtUtc,
                OffboardCoolOffDays = society.OffboardCoolOffDays,
                ExportPackId = society.ExportPackId,
                ExportGeneratedAtUtc = society.ExportGeneratedAtUtc,
                CoolOffStartedAtUtc = society.CoolOffStartedAtUtc,
                CoolOffEndsAtUtc = society.CoolOffEndsAtUtc,
                WipedAtUtc = society.WipedAtUtc,
                OffboardPhase = society.OffboardPhase,
                IsAccessBlocked = society.IsAccessBlocked,
            };
        }
    }
    
}
