using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using HubManagement.Core.Hubs.ValueObjects;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Messaging;
using SmartPackageHub.Common.Services.Messaging.Encoding;
using SmartPackageHub.Common.Services.Messaging.Guards;
using SmartPackageHub.Common.Services.Messaging.Models;

namespace HubManagement.Application.Returns.Services
{
    /// <summary>
    /// Creates in-app/push and optional SMS alerts for active society staff when a resident schedules a return pickup.
    /// </summary>
    internal static class ReturnPickupStaffNotifier
    {
        private const string StaffTemplateName = "StaffReturnPickupRequested";

        public static IReadOnlyList<OutboundMessageWorkItem> PrepareStaffNotices(
            IRepository<UserSociety>? userSocieties,
            IRepository<User>? users,
            IRepository<Notification> notifications,
            Package package,
            PackageReturn packageReturn,
            Resident? resident)
        {
            if (userSocieties is null || users is null || resident is null)
                return Array.Empty<OutboundMessageWorkItem>();

            var staffIds = userSocieties
                .FetchMulti(link => link.SocietyId == package.SocietyId, noTracking: true)
                .Select(link => link.UserId)
                .Distinct()
                .ToList();
            if (staffIds.Count == 0)
                return Array.Empty<OutboundMessageWorkItem>();

            var activeStaff = users
                .FetchMulti(user => staffIds.Contains(user.Id), noTracking: true)
                .AsEnumerable()
                .Where(user =>
                    user.Role?.Type == RoleType.Staff &&
                    string.Equals(user.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (activeStaff.Count == 0)
                return Array.Empty<OutboundMessageWorkItem>();

            var unit = FormatUnit(resident);
            var residentDisplay = string.IsNullOrWhiteSpace(unit)
                ? resident.FullName
                : $"{unit} ({resident.FullName})";
            var pickupPart = string.IsNullOrWhiteSpace(packageReturn.PickupWindowLabel)
                ? "pickup time not set"
                : packageReturn.PickupWindowLabel.Replace("·", ",", StringComparison.Ordinal);
            var summary = $"Return pickup {residentDisplay}, {pickupPart}. Collect parcel";
            var body = TransactionalSmsTemplates.ServiceAlert(summary, package.PkgNumber).Body;

            var smsItems = new List<OutboundMessageWorkItem>();
            foreach (var staff in activeStaff)
            {
                var push = Notification.Create(
                    package.SocietyId,
                    resident.Id,
                    package.Id,
                    NotificationChannel.Create(ChannelType.Push, staff.Id.ToString("D")),
                    MessageContent.Create(StaffTemplateName, body));
                push.MarkAsSent();
                notifications.Insert(push);

                if (staff.PhoneNumber is not { Length: > 0 } ||
                    !PhoneNumberGuard.TryNormalizeIndiaMobile(staff.PhoneNumber, out var local10))
                {
                    continue;
                }

                var idempotencyKey = $"return:{packageReturn.Id:N}:StaffPickup:{staff.Id:N}:SMS";
                var segments = SmsEncodingHelper.EstimateSegmentCount(body);
                var sms = Notification.Create(
                    package.SocietyId,
                    resident.Id,
                    package.Id,
                    NotificationChannel.Create(ChannelType.SMS, local10),
                    MessageContent.Create(StaffTemplateName, body),
                    idempotencyKey,
                    segmentCount: segments);
                notifications.Insert(sms);

                smsItems.Add(new OutboundMessageWorkItem(
                    sms.Id,
                    ChannelType.SMS.ToString(),
                    idempotencyKey,
                    DateTime.UtcNow));
            }

            return smsItems;
        }

        private static string? FormatUnit(Resident resident)
        {
            var flat = resident.Unit?.Value;
            var tower = resident.TowerWing;
            if (string.IsNullOrWhiteSpace(tower))
                return flat;
            if (string.IsNullOrWhiteSpace(flat))
                return tower;
            return $"{tower}-{flat}";
        }
    }
}
