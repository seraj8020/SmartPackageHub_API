namespace HubManagement.Application.Analytics.Services
{
    public sealed class ResidentDataExportTicket
    {
        private readonly byte[] _content;

        public ResidentDataExportTicket(
            string token,
            Guid actorUserId,
            string fileName,
            string contentType,
            byte[] content,
            DateTime expiresAtUtc)
        {
            ArgumentNullException.ThrowIfNull(token);
            ArgumentNullException.ThrowIfNull(fileName);
            ArgumentNullException.ThrowIfNull(contentType);
            ArgumentNullException.ThrowIfNull(content);
            Token = token;
            ActorUserId = actorUserId;
            FileName = fileName;
            ContentType = contentType;
            _content = content;
            ExpiresAtUtc = expiresAtUtc;
        }

        public string Token { get; }
        public Guid ActorUserId { get; }
        public string FileName { get; }
        public string ContentType { get; }
        public DateTime ExpiresAtUtc { get; }

        public byte[] GetContent() => _content;
    }
}
