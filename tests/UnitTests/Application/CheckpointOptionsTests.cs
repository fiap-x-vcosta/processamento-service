using Application.Options;

namespace UnitTests.Application;

public sealed class CheckpointOptionsTests
{
    [Fact]
    public void Default_EveryNFrames_EhDez()
    {
        var options = new CheckpointOptions();

        Assert.Equal(10, options.EveryNFrames);
        Assert.Equal("Checkpoint", CheckpointOptions.SectionName);
    }
}
