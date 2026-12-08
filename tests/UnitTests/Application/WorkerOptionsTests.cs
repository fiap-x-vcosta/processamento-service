using Application.Options;

namespace UnitTests.Application;

public sealed class WorkerOptionsTests
{
    [Fact]
    public void Defaults_LeaseEMaxAttempts()
    {
        var options = new WorkerOptions
        {
            InstanceId = "test-worker"
        };

        Assert.Equal(5, options.MaxAttempts);
        Assert.Equal(120, options.LeaseSeconds);
        Assert.Equal("test-worker", options.InstanceId);
    }
}