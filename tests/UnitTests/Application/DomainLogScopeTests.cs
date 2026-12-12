using Application.Logging;
using Microsoft.Extensions.Logging;
using Moq;

namespace UnitTests.Application;

public sealed class DomainLogScopeTests
{
    [Fact]
    public void Begin_IncluiEventNameEVideoIdEmCamelCase()
    {
        var videoId = Guid.NewGuid();
        IReadOnlyDictionary<string, object>? captured = null;
        var logger = new Mock<ILogger>();
        logger.Setup(l => l.BeginScope(It.IsAny<IReadOnlyDictionary<string, object>>()))
            .Callback<IReadOnlyDictionary<string, object>>(state => captured = state)
            .Returns(Mock.Of<IDisposable>());

        DomainLogScope.Begin(logger.Object, ObservabilityEventNames.JobSucesso, videoId);

        Assert.NotNull(captured);
        Assert.Equal("processamento.job.sucesso", captured!["eventName"]);
        Assert.Equal(videoId, captured["videoId"]);
    }

    [Fact]
    public void Begin_SemVideoId_OmiteChave()
    {
        IReadOnlyDictionary<string, object>? captured = null;
        var logger = new Mock<ILogger>();
        logger.Setup(l => l.BeginScope(It.IsAny<IReadOnlyDictionary<string, object>>()))
            .Callback<IReadOnlyDictionary<string, object>>(state => captured = state)
            .Returns(Mock.Of<IDisposable>());

        DomainLogScope.Begin(logger.Object, ObservabilityEventNames.WorkerLoopFalhou);

        Assert.NotNull(captured);
        Assert.False(captured!.ContainsKey("videoId"));
    }

    [Fact]
    public void Begin_ComDuracao_IncluiDuracaoSegundos()
    {
        IReadOnlyDictionary<string, object>? captured = null;
        var logger = new Mock<ILogger>();
        logger.Setup(l => l.BeginScope(It.IsAny<IReadOnlyDictionary<string, object>>()))
            .Callback<IReadOnlyDictionary<string, object>>(state => captured = state)
            .Returns(Mock.Of<IDisposable>());

        DomainLogScope.Begin(logger.Object, ObservabilityEventNames.JobSucesso, Guid.NewGuid(), 12.5);

        Assert.NotNull(captured);
        Assert.Equal(12.5, captured!["duracaoSegundos"]);
    }

    [Fact]
    public void Begin_ComRazoes_IncluiRazaoPorDuracaoVideoESegundosPorMb()
    {
        IReadOnlyDictionary<string, object>? captured = null;
        var logger = new Mock<ILogger>();
        logger.Setup(l => l.BeginScope(It.IsAny<IReadOnlyDictionary<string, object>>()))
            .Callback<IReadOnlyDictionary<string, object>>(state => captured = state)
            .Returns(Mock.Of<IDisposable>());

        DomainLogScope.Begin(
            logger.Object,
            ObservabilityEventNames.JobSucesso,
            Guid.NewGuid(),
            12.5,
            0.25,
            1.5);

        Assert.NotNull(captured);
        Assert.Equal(0.25, captured!["razaoPorDuracaoVideo"]);
        Assert.Equal(1.5, captured["segundosPorMb"]);
    }
}
