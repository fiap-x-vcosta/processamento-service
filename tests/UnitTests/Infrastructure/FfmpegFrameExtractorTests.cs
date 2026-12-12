using System.Diagnostics;
using System.Runtime.Versioning;
using Infrastructure.Media;

namespace UnitTests.Infrastructure;

[SupportedOSPlatform("linux")]
public sealed class FfmpegFrameExtractorTests : IDisposable
{
    private const string FakeFfmpeg = """
        #!/bin/sh
        src=""
        out=""
        while [ $# -gt 0 ]; do
          if [ "$1" = "-i" ]; then src="$2"; shift; fi
          out="$1"
          shift
        done
        mode=$(cat "$src")
        dir=$(dirname "$out")
        write() { printf '\377\330\377\331' > "$dir/$1.jpg"; }
        case "$mode" in
          ok:*)
            n=${mode#ok:}; i=0
            while [ "$i" -lt "$n" ]; do write "$i"; i=$((i+1)); sleep 0.05; done
            exit 0;;
          falha-parcial)
            write 0; write 1; echo "erro simulado" >&2; exit 1;;
          falha)
            echo "erro simulado" >&2; exit 1;;
          travado)
            echo $$ > "$dir/pid"; write 0; write 1; sleep 60;;
        esac
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ffx-{Guid.NewGuid():N}");

    public FfmpegFrameExtractorTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task ExtractSampledFramesAsync_EntregaFramesEmOrdemComIndiceDaFonte()
    {
        var (extractor, source, output) = Prepare("ok:5");
        var entregues = new List<(int Index, string Path)>();

        await foreach (var frame in extractor.ExtractSampledFramesAsync(source, output, 30))
        {
            Assert.True(File.Exists(frame.Path));
            entregues.Add((frame.SourceIndex, frame.Path));
        }

        Assert.Equal([0, 30, 60, 90, 120], entregues.Select(f => f.Index));
        Assert.All(entregues, f => Assert.EndsWith(".jpg", f.Path));
    }

    [Fact]
    public async Task ExtractSampledFramesAsync_FfmpegFalha_LancaComStderrSemEntregarFrameParcial()
    {
        var (extractor, source, output) = Prepare("falha-parcial");
        var entregues = new List<int>();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var frame in extractor.ExtractSampledFramesAsync(source, output, 30))
            {
                entregues.Add(frame.SourceIndex);
            }
        });

        Assert.Equal([0], entregues);
        Assert.Contains("erro simulado", ex.Message);
    }

    [Fact]
    public async Task ExtractSampledFramesAsync_FfmpegFalhaSemFrames_Lanca()
    {
        var (extractor, source, output) = Prepare("falha");

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in extractor.ExtractSampledFramesAsync(source, output, 30))
            {
            }
        });
    }

    [Fact]
    public async Task ExtractSampledFramesAsync_ConsumidorParaCedo_EncerraProcesso()
    {
        var (extractor, source, output) = Prepare("travado");

        await foreach (var _ in extractor.ExtractSampledFramesAsync(source, output, 30))
        {
            break;
        }

        AssertProcessoEncerrado(output);
    }

    [Fact]
    public async Task ExtractSampledFramesAsync_Cancelado_LancaEEncerraProcesso()
    {
        var (extractor, source, output) = Prepare("travado");
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in extractor.ExtractSampledFramesAsync(source, output, 30, cts.Token))
            {
                cts.Cancel();
            }
        });

        AssertProcessoEncerrado(output);
    }

    [Fact]
    public async Task ExtractSampledFramesAsync_ArgumentosInvalidos_Lanca()
    {
        var extractor = new FfmpegFrameExtractor();

        await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            await foreach (var _ in extractor.ExtractSampledFramesAsync(" ", _root, 30))
            {
            }
        });
        await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            await foreach (var _ in extractor.ExtractSampledFramesAsync("origem", " ", 30))
            {
            }
        });
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
        {
            await foreach (var _ in extractor.ExtractSampledFramesAsync("origem", _root, 0))
            {
            }
        });
    }

    private static void AssertProcessoEncerrado(string output)
    {
        var pid = int.Parse(File.ReadAllText(Path.Combine(output, "pid")).Trim());
        var limite = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < limite && ProcessoVivo(pid))
        {
            Thread.Sleep(50);
        }

        Assert.False(ProcessoVivo(pid));
    }

    private static bool ProcessoVivo(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private (FfmpegFrameExtractor Extractor, string Source, string Output) Prepare(string mode)
    {
        var script = Path.Combine(_root, "ffmpeg-fake.sh");
        File.WriteAllText(script, FakeFfmpeg.Replace("\r\n", "\n"));
        File.SetUnixFileMode(
            script,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var source = Path.Combine(_root, $"source-{mode}");
        File.WriteAllText(source, mode);
        return (new FfmpegFrameExtractor(script), source, Path.Combine(_root, $"out-{mode}"));
    }
}
