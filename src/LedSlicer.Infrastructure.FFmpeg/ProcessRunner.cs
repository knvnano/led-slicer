using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using LedSlicer.Application;

namespace LedSlicer.Infrastructure.FFmpeg;

public sealed class ProcessRunner(ILogFeed? log = null)
{
    public async Task<byte[]> RunAsync(string executable, IEnumerable<string> arguments,
        CancellationToken cancellationToken = default, Action<string>? outputLine = null, int maxOutputBytes = 32_000_000)
    {
        cancellationToken.ThrowIfCancellationRequested();
        log?.Write("DEBUG", $"Запуск {Path.GetFileName(executable)}");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        try { process.Start(); }
        catch (Win32Exception ex) { throw new InvalidOperationException($"Не удалось запустить {executable}. Укажите путь в настройках.", ex); }
        using var registration = cancellationToken.Register(() => Kill(process));
        var errors = new StringBuilder();
        var stderr = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync() is { } line)
            {
                errors.AppendLine(line);
                if (errors.Length > 32_768) errors.Remove(0, errors.Length - 32_768);
            }
        }, CancellationToken.None);
        using var bytes = new MemoryStream();
        try
        {
            if (outputLine is null)
            {
                var buffer = new byte[65536]; int count;
                while ((count = await process.StandardOutput.BaseStream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    if (bytes.Length + count > maxOutputBytes) throw new InvalidDataException("Ответ FFmpeg превышает лимит предпросмотра.");
                    bytes.Write(buffer, 0, count);
                }
            }
            else while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line) outputLine(line);
            await process.WaitForExitAsync(cancellationToken); await stderr;
            cancellationToken.ThrowIfCancellationRequested();
            if (process.ExitCode != 0)
            {
                log?.Write("ERROR", $"FFmpeg/ffprobe: код {process.ExitCode}\n{errors}");
                throw new InvalidOperationException($"FFmpeg/ffprobe: код {process.ExitCode}\n{errors}");
            }
            return bytes.ToArray();
        }
        finally { Kill(process); await process.WaitForExitAsync(CancellationToken.None); await stderr; }
    }
    private static void Kill(Process process)
    {
        try { if (!process.HasExited) process.Kill(true); }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
    }
}
