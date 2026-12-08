using Domain.Services;

namespace UnitTests.Domain.Services;

public sealed class MidiaObjectKeysTests
{
    [Fact]
    public void Frame_E_Zip_SaoDeterministicos()
    {
        var videoId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        Assert.Equal(
            "11111111-1111-1111-1111-111111111111/frames/3.jpg",
            MidiaObjectKeys.Frame(videoId, 3));
        Assert.Equal(
            "11111111-1111-1111-1111-111111111111/frames.zip",
            MidiaObjectKeys.Zip(videoId));
    }
}
