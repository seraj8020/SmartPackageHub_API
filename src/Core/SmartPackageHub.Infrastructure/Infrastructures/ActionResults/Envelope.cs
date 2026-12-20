using System.Diagnostics;
using System.Net;

namespace SmartPackageHub.Infrastructures.ActionResults
{
    public class Envelope
    {
        public int Status { get; set; }
        public string? ErrorMessage { get; set; }
        public DateTime Timestamp { get; set; }
        public string? TraceId { get; set; }

        protected Envelope(int status, string? errorMessage, DateTime timestamp, string? traceId)
        {
            Status = status;
            ErrorMessage = errorMessage;
            Timestamp = timestamp;
            TraceId = traceId;
        }

        protected Envelope()
        {

        }

        public static Envelope Create(string error, HttpStatusCode statusCode)
        {
            var activity = Activity.Current;
            var correlationId = activity?.GetTagItem("correlation.id") as string;
            var traceId = correlationId ?? activity?.TraceId.ToString() ?? activity?.Id;
            return new Envelope((int)statusCode, error, DateTime.UtcNow, traceId);
        }

        public EnvelopeObjectResult ToActionResult()
        {
            return new EnvelopeObjectResult(this);
        }
    }

    
}
