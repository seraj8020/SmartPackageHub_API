using HubManagement.Application.Intake.Services;
using HubManagement.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HubManagement.Workers.UnitTests;

public sealed class HubWorkersRegistrationTests
{
    [Fact]
    public void AddHubManagementWorkers_RegistersSixHostedServices()
    {
        var services = new ServiceCollection();
        services.AddHubManagementWorkers();

        var hosted = services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService)).ToList();

        Assert.Equal(6, hosted.Count);
    }

    [Fact]
    public void AddHubManagementWorkers_RegistersOutboundAndRetentionWorkers()
    {
        var services = new ServiceCollection();
        services.AddHubManagementWorkers();
        var implementations = services
            .Where(descriptor => descriptor.ServiceType == typeof(IHostedService))
            .Select(descriptor => descriptor.ImplementationType)
            .ToHashSet();

        Assert.Contains(typeof(OutboundMessageWorker), implementations);
        Assert.Contains(typeof(RetentionPurgeWorker), implementations);
        Assert.Contains(typeof(OtpRetentionPurgeWorker), implementations);
    }

    [Fact]
    public void IntakeNotificationWorker_CanBeConstructedWithDependencies()
    {
        var worker = new IntakeNotificationWorker(
            new IntakeNotificationChannel(),
            Mock.Of<IServiceScopeFactory>(),
            NullLogger<IntakeNotificationWorker>.Instance);

        Assert.NotNull(worker);
    }
}
