namespace HubManagement.Application.HubResidents.Services
{
    public sealed class ResidentPiiPurgeCounts
    {
        public int PackagesAnonymised { get; set; }
        public int PackagesRedactedInFlight { get; set; }
        public int SupportTicketsScrubbed { get; set; }
    }
}
