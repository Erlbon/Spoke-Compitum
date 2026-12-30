// Licensed under the Apache License 2.0.
// One running copy for each user, because the list of sessions is one file. A second start hands what it asks for to
// the copy that runs, which comes to the front.

using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Compitum;

/// <summary>What a start of the program asks for: the folder it was started from, the tool to open at once, and the Claude Code
/// session of that folder to continue.</summary>
internal sealed record StartRequest(string Folder, string? Open, string? Continue = null);

internal sealed class OneCopy : IDisposable
{
    private readonly FileStream _lock;
    private readonly string _pipeName;
    private readonly CancellationTokenSource _stop = new();

    private OneCopy(FileStream held, string pipeName) => (_lock, _pipeName) = (held, pipeName);

    /// <summary>Holds the lock file until it is disposed or the process ends. Null when a running copy has taken the request instead.</summary>
    /// <exception cref="TimeoutException">Another copy holds the lock and does not answer.</exception>
    public static OneCopy? ClaimOrHandOver(string lockFile, string pipeName, StartRequest request, TimeSpan limit)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(lockFile)!);
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < limit)
        {
            try { return new OneCopy(File.Open(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), pipeName); }
            catch (IOException) { }

            // The other copy can be starting or closing at this moment: then it does not answer, and the next round tries both again.
            try { if (HandOver(pipeName, request, limit - clock.Elapsed).GetAwaiter().GetResult()) return null; }
            catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException) { }
            Thread.Sleep(100);
        }
        throw new TimeoutException();
    }

    private static async Task<bool> HandOver(string pipeName, StartRequest request, TimeSpan limit)
    {
        using var stop = new CancellationTokenSource(limit > TimeSpan.Zero ? limit : TimeSpan.Zero);
        await using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(500, stop.Token).ConfigureAwait(false);
        AllowSetForegroundWindow(-1);   // Windows lets only the program that the user just started pass the front on.
        await pipe.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(request).Append((byte)'\n').ToArray(), stop.Token).ConfigureAwait(false);
        return await pipe.ReadAsync(new byte[1], stop.Token).ConfigureAwait(false) == 1;
    }

    /// <summary>Gives each later start to <paramref name="take"/>, which says whether it took it.</summary>
    public async Task Listen(Func<StartRequest, Task<bool>> take)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                limit.CancelAfter(TimeSpan.FromSeconds(5));
                using var reader = new StreamReader(pipe, leaveOpen: true);
                string? line = await reader.ReadLineAsync(limit.Token).ConfigureAwait(false);
                if (line is null || JsonSerializer.Deserialize<StartRequest>(line) is not { } request) continue;
                // Any program of this user can write here, so the id is checked on this side too.
                if (await take(request with { Continue = Dispatch.SessionId(request.Continue) }).ConfigureAwait(false)) await pipe.WriteAsync(new byte[] { 1 }, limit.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or OperationCanceledException)
            {
                // That start went away or the pipe is not free yet. The next one gets a new pipe.
                await Task.Delay(100).ConfigureAwait(false);
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _lock.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
