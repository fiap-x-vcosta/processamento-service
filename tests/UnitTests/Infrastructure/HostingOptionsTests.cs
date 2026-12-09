using Infrastructure.Options;

namespace UnitTests.Infrastructure;

public sealed class HostingOptionsTests
{
    [Fact]
    public void Defaults_SubscriptionsEWorkers()
    {
        var options = new HostingOptions();

        Assert.True(options.RunWorkers);
        Assert.True(options.MigrateOnStartup);
        Assert.True(options.ConsumeUploadVideo);
        Assert.True(options.ConsumeCancelamento);
        Assert.Equal("processamento-upload-video-atualizado", options.UploadVideoSubscriptionId);
        Assert.Equal("processamento-cancelamento-solicitado", options.CancelamentoSubscriptionId);
    }
}
