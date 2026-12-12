using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Application.Abstractions.Media;

namespace Infrastructure.Media;

public sealed class FfmpegFrameExtractor(string ffmpegPath) : IFrameExtractor
{
    private const string DefaultFfmpegPath = "/usr/bin/ffmpeg";

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    public FfmpegFrameExtractor()
        : this(DefaultFfmpegPath)
    {
    }

    public async IAsyncEnumerable<ExtractedFrame> ExtractSampledFramesAsync(
        string sourcePath,
        string outputDirectory,
        int frameStep,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentOutOfRangeException.ThrowIfLessThan(frameStep, 1);

        Directory.CreateDirectory(outputDirectory);
        var step = frameStep.ToString(CultureInfo.InvariantCulture);
        var start = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            ArgumentList =
            {
                "-nostdin",
                "-hide_banner",
                "-loglevel", "error",
                "-y",
                "-i", sourcePath,
                "-vf", $"select=not(mod(n\\,{step}))",
                "-vsync", "vfr",
                "-start_number", "0",
                "-q:v", "2",
                Path.Combine(outputDirectory, "%d.jpg")
            },
            RedirectStandardError = true,
            UseShellExecute = false
        };

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Não foi possível iniciar ffmpeg.");
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);

        try
        {
            var ordinal = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var exited = process.HasExited;
                var current = FramePath(outputDirectory, ordinal);
                if (File.Exists(FramePath(outputDirectory, ordinal + 1)))
                {
                    yield return new ExtractedFrame(ordinal * frameStep, current);
                    ordinal++;
                    continue;
                }

                if (!exited)
                {
                    await Task.Delay(PollInterval, cancellationToken);
                    continue;
                }

                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"Falha ao extrair frames com ffmpeg. {await stderr}");
                }

                if (File.Exists(current))
                {
                    yield return new ExtractedFrame(ordinal * frameStep, current);
                    ordinal++;
                    continue;
                }

                break;
            }
        }
        finally
        {
            await StopAsync(process);
        }
    }

    private static string FramePath(string outputDirectory, int ordinal) =>
        Path.Combine(outputDirectory, $"{ordinal.ToString(CultureInfo.InvariantCulture)}.jpg");

    private static async Task StopAsync(Process process)
    {
        if (process.HasExited)
        {
            return;
        }

        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            return;
        }

        await process.WaitForExitAsync(CancellationToken.None);
    }
}
