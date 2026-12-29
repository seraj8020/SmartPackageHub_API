using System.Collections.Concurrent;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Google.Cloud.Storage.V1;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.Services.Storage.Abstractions;
using SmartPackageHub.Common.Services.Storage.DTOs;
using SmartPackageHub.Common.Services.Storage.Options;
using Object = Google.Apis.Storage.v1.Data.Object;

namespace SmartPackageHub.Common.Services.Storage.Services
{
    /// <summary>
    /// Google Cloud Storage backend for intake photos.
    /// Object layout mirrors the local store: arrival/* (normal), damage/* (when marked damaged).
    /// Legacy objects under parcel-blobs/ remain readable.
    /// </summary>
    public sealed class GcsParcelPhotoStore : IParcelPhotoStore
    {
        private static readonly JsonSerializerOptions MetaJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
        };

        private static readonly Action<ILogger, string, string, Exception?> LogUploaded =
            LoggerMessage.Define<string, string>(
                LogLevel.Debug,
                new EventId(1, nameof(GcsParcelPhotoStore)),
                "Uploaded photo object {ObjectName} to bucket {Bucket}");

        private readonly StorageClient _storage;
        private readonly string _bucket;
        private readonly string _prefix;
        private readonly ILogger<GcsParcelPhotoStore> _logger;
        private readonly ConcurrentDictionary<string, StoredParcelPhoto> _recent = new(StringComparer.OrdinalIgnoreCase);

        public GcsParcelPhotoStore(
            IOptions<ParcelPhotoStorageOptions> options,
            ILogger<GcsParcelPhotoStore> logger)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(logger);

            var settings = options.Value;
            if (string.IsNullOrWhiteSpace(settings.Bucket))
                throw new InvalidOperationException(
                    "ParcelPhotoStorage:Bucket is required when Provider=Gcs.");

            _bucket = settings.Bucket.Trim();
            _prefix = NormalizePrefix(settings.ObjectPrefix);
            _logger = logger;
            // Uses Application Default Credentials (VM SA, GOOGLE_APPLICATION_CREDENTIALS, etc.).
            _storage = StorageClient.Create();
        }

        public async Task<StoredParcelPhoto> SaveAsync(
            string clientPhotoId,
            ReadOnlyMemory<byte> bytes,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            var id = RequireGuid(clientPhotoId);
            if (_recent.TryGetValue(id, out var cached))
                return cached;

            // New confirm uploads already use a fresh client photo id. Skip the two
            // meta downloads that miss on every first save; a retry overwrites the same objects.
            var key = PhotoStoragePaths.ArrivalBlob(id);
            var objectName = ObjectName(key);
            var type = string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType;

            var stored = new StoredParcelPhoto(
                id,
                key,
                Convert.ToHexString(SHA256.HashData(bytes.Span)),
                type,
                bytes.Length);

            var metaBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(stored));
            await Task.WhenAll(
                    UploadMemoryAsync(objectName, bytes, type, cancellationToken),
                    UploadBytesAsync(objectName + ".meta.json", metaBytes, "application/json", cancellationToken))
                .ConfigureAwait(false);

            _recent[id] = stored;
            LogUploaded(_logger, objectName, _bucket, null);
            return stored;
        }

        public async Task<StoredParcelPhoto?> FindAsync(
            string clientPhotoId,
            CancellationToken cancellationToken = default)
        {
            if (!Guid.TryParse(clientPhotoId, out var id))
                return null;

            var guid = id.ToString("D");
            if (_recent.TryGetValue(guid, out var cached))
                return cached;

            foreach (var metaRelative in new[]
                     {
                         PhotoStoragePaths.ArrivalMeta(guid),
                         PhotoStoragePaths.LegacyArrivalMeta(guid),
                     })
            {
                var metaName = ObjectName(metaRelative);
                try
                {
                    var stream = new MemoryStream();
                    await using (stream.ConfigureAwait(false))
                    {
                        await _storage.DownloadObjectAsync(_bucket, metaName, stream, cancellationToken: cancellationToken)
                            .ConfigureAwait(false);
                        stream.Position = 0;
                        var found = await JsonSerializer.DeserializeAsync<StoredParcelPhoto>(
                                stream,
                                MetaJsonOptions,
                                cancellationToken)
                            .ConfigureAwait(false);
                        if (found != null)
                            _recent[guid] = found;
                        return found;
                    }
                }
                catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    // try next location (arrival/ then legacy parcel-blobs/)
                }
            }

            return null;
        }

        public async Task WriteLinkAsync(
            string clientPhotoId,
            Guid intakeId,
            Guid packageId,
            CancellationToken cancellationToken = default)
        {
            var id = RequireGuid(clientPhotoId);
            var objectName = ObjectName(PhotoStoragePaths.ArrivalLink(id));
            var payload = Encoding.UTF8.GetBytes($"{intakeId:D}|{packageId:D}");
            await UploadBytesAsync(objectName, payload, "text/plain", cancellationToken).ConfigureAwait(false);
        }

        public async Task<(Guid IntakeId, Guid PackageId)?> ReadLinkAsync(
            string clientPhotoId,
            CancellationToken cancellationToken = default)
        {
            if (!Guid.TryParse(clientPhotoId, out var id))
                return null;

            var guid = id.ToString("D");
            foreach (var linkRelative in new[]
                     {
                         PhotoStoragePaths.ArrivalLink(guid),
                         PhotoStoragePaths.LegacyArrivalLink(guid),
                     })
            {
                var objectName = ObjectName(linkRelative);
                try
                {
                    var stream = new MemoryStream();
                    await using (stream.ConfigureAwait(false))
                    {
                        await _storage.DownloadObjectAsync(_bucket, objectName, stream, cancellationToken: cancellationToken)
                            .ConfigureAwait(false);
                        var text = Encoding.UTF8.GetString(stream.ToArray());
                        var parts = text.Split('|');
                        if (parts.Length != 2 ||
                            !Guid.TryParse(parts[0], out var intakeId) ||
                            !Guid.TryParse(parts[1], out var packageId))
                        {
                            return null;
                        }

                        return (intakeId, packageId);
                    }
                }
                catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    // try next location
                }
            }

            return null;
        }

        public async Task<string> SaveDamageAsync(
            Guid intakeId,
            ReadOnlyMemory<byte> bytes,
            CancellationToken cancellationToken = default)
        {
            // Damaged packages only — separate directory from arrival/.
            var key = PhotoStoragePaths.DamageBlob(intakeId);
            var objectName = ObjectName(key);
            await UploadMemoryAsync(objectName, bytes, "image/jpeg", cancellationToken)
                .ConfigureAwait(false);
            LogUploaded(_logger, objectName, _bucket, null);
            return key;
        }

        public async Task<string> SaveReturnAsync(
            Guid returnId,
            int sortOrder,
            ReadOnlyMemory<byte> bytes,
            CancellationToken cancellationToken = default)
        {
            var key = $"returns/{returnId:N}/{sortOrder}.jpg";
            var objectName = ObjectName(key);
            await UploadMemoryAsync(objectName, bytes, "image/jpeg", cancellationToken)
                .ConfigureAwait(false);
            LogUploaded(_logger, objectName, _bucket, null);
            return key;
        }

        public async Task<string> SaveHandoverAsync(
            Guid deliveryId,
            string kind,
            ReadOnlyMemory<byte> bytes,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(contentType);
            var safeKind = string.IsNullOrWhiteSpace(kind) ? "photo" : kind.Trim().ToUpperInvariant();
            var mime = string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType.Trim();
            var ext = HandoverFileExtension(mime);
            var key = $"handover/{deliveryId:N}/{safeKind}.{ext}";
            var objectName = ObjectName(key);
            await UploadMemoryAsync(objectName, bytes, mime, cancellationToken)
                .ConfigureAwait(false);
            LogUploaded(_logger, objectName, _bucket, null);
            return key;
        }

        private static string HandoverFileExtension(string contentType)
        {
            if (contentType.Contains("png", StringComparison.OrdinalIgnoreCase))
                return "png";
            if (contentType.Contains("svg", StringComparison.OrdinalIgnoreCase))
                return "svg";
            return "jpg";
        }

        public async Task<ParcelPhotoReadUrl?> CreateReadUrlAsync(
            string storageKey,
            TimeSpan lifetime,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
                return null;
            if (lifetime <= TimeSpan.Zero)
                lifetime = TimeSpan.FromMinutes(15);

            var objectName = ObjectName(storageKey.Trim());
            var credential = await Google.Apis.Auth.OAuth2.GoogleCredential
                .GetApplicationDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            var signer = UrlSigner.FromCredential(credential);
            var expiresAt = DateTime.UtcNow.Add(lifetime);
            var url = await signer.SignAsync(
                    _bucket,
                    objectName,
                    lifetime,
                    HttpMethod.Get,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return new ParcelPhotoReadUrl(new Uri(url), expiresAt);
        }

        public async Task<byte[]?> ReadBytesAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
                return null;

            var objectName = ObjectName(storageKey.Trim());
            try
            {
                var stream = new MemoryStream();
                await using (stream.ConfigureAwait(false))
                {
                    await _storage.DownloadObjectAsync(_bucket, objectName, stream, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    return stream.ToArray();
                }
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(storageKey) ||
                string.Equals(storageKey.Trim(), "purged", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var normalizedKey = storageKey.Trim();
            var objectName = ObjectName(normalizedKey);
            await DeleteObjectIfPresentAsync(objectName, cancellationToken).ConfigureAwait(false);
            if (normalizedKey.StartsWith("arrival/", StringComparison.OrdinalIgnoreCase) ||
                normalizedKey.StartsWith("parcel-blobs/", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var suffix in new[] { ".meta.json", ".link" })
                {
                    await DeleteObjectIfPresentAsync(objectName + suffix, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        private async Task DeleteObjectIfPresentAsync(string objectName, CancellationToken cancellationToken)
        {
            try
            {
                await _storage.DeleteObjectAsync(_bucket, objectName, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
            {
                // Deletion is idempotent; continue cleaning any remaining sidecars.
            }
        }

        private Task UploadBytesAsync(
            string objectName,
            byte[] payload,
            string contentType,
            CancellationToken cancellationToken) =>
            UploadMemoryAsync(objectName, payload, contentType, cancellationToken);

        private async Task UploadMemoryAsync(
            string objectName,
            ReadOnlyMemory<byte> payload,
            string contentType,
            CancellationToken cancellationToken)
        {
            Stream stream = MemoryMarshal.TryGetArray(payload, out var segment) && segment.Array is not null
                ? new MemoryStream(segment.Array, segment.Offset, segment.Count, writable: false)
                : new MemoryStream(payload.ToArray(), writable: false);
            await using (stream.ConfigureAwait(false))
            {
                var obj = new Object
                {
                    Bucket = _bucket,
                    Name = objectName,
                    ContentType = contentType,
                };
                await _storage.UploadObjectAsync(obj, stream, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        private string ObjectName(string relativeKey)
        {
            var key = relativeKey.Replace('\\', '/').TrimStart('/');
            return string.IsNullOrEmpty(_prefix) ? key : _prefix + key;
        }

        private static string NormalizePrefix(string? prefix)
        {
            if (string.IsNullOrWhiteSpace(prefix))
                return string.Empty;

            var value = prefix.Trim().Replace('\\', '/').Trim('/');
            return string.IsNullOrEmpty(value) ? string.Empty : value + "/";
        }

        private static string RequireGuid(string clientPhotoId)
        {
            if (!Guid.TryParse(clientPhotoId, out var id))
                throw new InvalidOperationException("Photo id is not valid");

            return id.ToString("D");
        }
    }
}
