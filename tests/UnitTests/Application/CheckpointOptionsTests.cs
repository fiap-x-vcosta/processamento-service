using Application.Options;

namespace UnitTests.Application;

public sealed class CheckpointOptionsTests
{
    [Fact]
    public void Default_EveryNFrames_EhUm()
    {
        var options = new CheckpointOptions();

        Assert.Equal(1, options.EveryNFrames);
        Assert.Equal("Checkpoint", CheckpointOptions.SectionName);
    }
}
