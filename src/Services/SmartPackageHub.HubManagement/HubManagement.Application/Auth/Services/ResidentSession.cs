namespace HubManagement.Application.Auth.Services
{
    /// <param name="ResidentId">Owning resident.</param>
    /// <param name="Generation">Must match the current generation in cache; bumped on soft erase.</param>
    public sealed record ResidentSession(Guid ResidentId, int Generation = 0);
}
