using Infrastructure.Options;

namespace UnitTests.Infrastructure;

public sealed class HostingOptionsTests
{
    [Fact]
    public void Defaults_SubscriptionsEWorkers()
    {
        var options = new HostingOptions();

        Assert.True(options.RunWorkers);
        Assert.False(options.RunHandoffConsumer);
        Assert.True(options.MigrateOnStartup);
        Assert.Equal("processamento-upload-video-atualizado", options.UploadVideoSubscriptionId);
        Assert.Equal("processamento-cancelamento-solicitado", options.CancelamentoSubscriptionId);
    }
}
