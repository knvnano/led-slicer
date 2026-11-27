using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure.FFmpeg;

public sealed partial class MediaService
{
    public async IAsyncEnumerable<PreviewFrame> StreamAsync(MediaSource source, double seconds,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        const int previewFps = 12;
        var width = Math.Min(source.Width, settings.Current.PreviewMaxWidth);
        var height = Math.Max(1, (int)Math.Round((double)source.Height * width / source.Width));
        var start = new ProcessStartInfo(settings.Current.FfmpegPath) { UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in new[] { "-v", "error", "-nostdin", "-ss", seconds.ToString("0.######", CultureInfo.InvariantCulture),
            "-re", "-i", source.Path, "-map", "0:V:0", "-vf", $"scale={width}:{height},setsar=1,fps={previewFps}",
            "-an", "-f", "rawvideo", "-pix_fmt", "bgra", "pipe:1" }) start.ArgumentList.Add(arg);
        using var process = new Process { StartInfo = start };
        try { process.Start(); }
        catch (Win32Exception ex) { throw new InvalidOperationException("FFmpeg не найден. Проверьте настройки.", ex); }
        using var registration = cancellationToken.Register(() => Stop(process));
        var errors = new StringBuilder();
        var stderr = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync() is { } line)
            { errors.AppendLine(line); if (errors.Length > 8192) errors.Remove(0, errors.Length - 8192); }
        }, CancellationToken.None);
        var index = 0;
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var bytes = new byte[checked(width * height * 4)]; var offset = 0;
                while (offset < bytes.Length)
                {
                    var count = await process.StandardOutput.BaseStream.ReadAsync(bytes.AsMemory(offset), cancellationToken);
                    if (count == 0) break; offset += count;
                }
                if (offset == 0) break;
                if (offset != bytes.Length) throw new InvalidDataException("FFmpeg вернул неполный кадр предпросмотра.");
                yield return new(width, height, seconds + index++ / (double)previewFps, bytes);
            }
            await process.WaitForExitAsync(cancellationToken); await stderr;
            cancellationToken.ThrowIfCancellationRequested();
            if (process.ExitCode != 0) throw new InvalidOperationException($"Ошибка воспроизведения: {errors}");
        }
        finally { Stop(process); await process.WaitForExitAsync(CancellationToken.None); await stderr; }
    }
    private static void Stop(Process process)
    {
        try { if (!process.HasExited) process.Kill(true); }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
    }
}
