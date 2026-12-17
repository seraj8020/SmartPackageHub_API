namespace SmartPackageHub.HubManagement.Api.Models;

public sealed record CreateErasureRequest(bool? Confirmed, string? Subject, string? Urgency, string? Message);
