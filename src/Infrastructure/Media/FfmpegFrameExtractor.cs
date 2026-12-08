using System.Diagnostics;
using System.Globalization;
using Application.Abstractions.Media;

namespace Infrastructure.Media;

public sealed class FfmpegFrameExtractor : IFrameExtractor
{
    public async Task ExtractFrameJpegAsync(
        string sourcePath,
        int frameIndex,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var start = new ProcessStartInfo
        {
            FileName = "/usr/bin/ffmpeg",
            ArgumentList =
            {
                "-y",
                "-i", sourcePath,
                "-vf", $"select=eq(n\\,{frameIndex.ToString(CultureInfo.InvariantCulture)})",
                "-vsync", "vfr",
                "-frames:v", "1",
                "-q:v", "2",
                outputPath
            },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Não foi possível iniciar ffmpeg.");

        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0 || !File.Exists(outputPath))
        {
            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            throw new InvalidOperationException(
                $"Falha ao extrair frame {frameIndex} com ffmpeg. {stderr}");
        }
    }
}
