using System.Text.Json;
using System.Text.Json.Nodes;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Analytics.Services
{
    public sealed class SensitiveAuditWriter
    {
        private static readonly HashSet<string> ForbiddenKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "otp",
            "code",
            "token",
            "pickupOtp",
            "password",
            "secret",
            "rawOtp",
        };

        private readonly IRepository<AuditLog> _auditLogs;
        private readonly IUnitOfWork _unitOfWork;

        public SensitiveAuditWriter(IRepository<AuditLog> auditLogs, IUnitOfWork unitOfWork)
        {
            _auditLogs = auditLogs;
            _unitOfWork = unitOfWork;
        }

        public void Stage(
            Guid societyId,
            Guid actorUserId,
            string entityName,
            Guid entityId,
            string action,
            object? details = null)
        {
            if (societyId == Guid.Empty || actorUserId == Guid.Empty || entityId == Guid.Empty)
                return;
            if (string.IsNullOrWhiteSpace(entityName) || string.IsNullOrWhiteSpace(action))
                return;

            _auditLogs.Insert(AuditLog.Create(
                societyId,
                actorUserId,
                entityName.Trim(),
                entityId,
                action.Trim(),
                DateTime.UtcNow,
                Sanitize(details)));
        }

        public async Task WriteAsync(
            Guid societyId,
            Guid actorUserId,
            string entityName,
            Guid entityId,
            string action,
            object? details,
            CancellationToken cancellationToken)
        {
            Stage(societyId, actorUserId, entityName, entityId, action, details);
            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        public Task CommitAsync(CancellationToken cancellationToken) =>
            _unitOfWork.CommitAsync(cancellationToken);

        public static string? Sanitize(object? details)
        {
            if (details is null)
                return null;

            JsonNode? node;
            try
            {
                if (details is string text)
                {
                    if (string.IsNullOrWhiteSpace(text))
                        return null;
                    node = JsonNode.Parse(text);
                }
                else
                {
                    node = details as JsonNode ?? JsonSerializer.SerializeToNode(details);
                }
            }
            catch (JsonException)
            {
                return null;
            }

            StripForbidden(node);
            var json = node?.ToJsonString();
            if (string.IsNullOrWhiteSpace(json) || json is "{}" or "[]" or "null")
                return null;
            return json.Length <= 2000 ? json : json[..2000];
        }

        private static void StripForbidden(JsonNode? node)
        {
            if (node is JsonObject obj)
            {
                var remove = obj
                    .Select(pair => pair.Key)
                    .Where(key => ForbiddenKeys.Contains(key))
                    .ToList();
                foreach (var key in remove)
                    obj.Remove(key);
                foreach (var pair in obj)
                    StripForbidden(pair.Value);
                return;
            }

            if (node is JsonArray array)
            {
                foreach (var item in array)
                    StripForbidden(item);
            }
        }
    }
}
