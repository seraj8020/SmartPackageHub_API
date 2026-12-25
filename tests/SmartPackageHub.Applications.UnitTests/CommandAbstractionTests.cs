using Moq;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace SmartPackageHub.Applications.UnitTests;

public sealed class CommandAbstractionTests
{
    [Fact]
    public void CommandResult_DefaultsToUnsuccessful()
    {
        var result = new CommandResult();
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void CommandResult_CanMarkSuccess()
    {
        var result = new CommandResult { IsSuccess = true };
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task CommandHandler_CommitsThroughUnitOfWorkWhenUsedByConcreteHandler()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(work => work.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new SampleHandler(unitOfWork.Object);

        await handler.RunAsync();

        unitOfWork.Verify(work => work.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class SampleHandler : CommandHandler
    {
        public SampleHandler(IUnitOfWork unitOfWork) : base(unitOfWork)
        {
        }

        public Task<bool> RunAsync() => UnitOfWork!.CommitAsync();
    }
}
