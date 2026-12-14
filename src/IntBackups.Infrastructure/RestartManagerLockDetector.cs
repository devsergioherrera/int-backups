using System.Diagnostics;
using IntBackups.Application.Ports;

namespace IntBackups.Infrastructure;

/// <summary>T11. Windows Restart Manager (rstrtmgr.dll: RmStartSession, RmRegisterResources, RmGetList, RmEndSession)
/// over every file under the sources. Returns distinct processes; DisplayName = RM_PROCESS_INFO.strAppName
/// (fallback: process name). On non-Windows returns an empty list.</summary>
public sealed class RestartManagerLockDetector : ILockDetector
{
    public Task<IReadOnlyList<LockingProcess>> FindLockingProcessesAsync(IReadOnlyList<string> sources, CancellationToken ct) =>
        OperatingSystem.IsWindows()
            ? Task.Run(() => Find(sources, ct), ct)
            : Task.FromResult<IReadOnlyList<LockingProcess>>([]);

    // A Restart Manager error yields an empty list: the archiver still fails loudly on a file it cannot read.
    private static unsafe IReadOnlyList<LockingProcess> Find(IReadOnlyList<string> sources, CancellationToken ct)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = true };
        var files = sources
            .Where(Directory.Exists)
            .SelectMany(source => Directory.EnumerateFiles(source, "*", options));

        var sessionKey = stackalloc char[RestartManager.SessionKeyLength + 1];
        if (RestartManager.RmStartSession(out var session, 0, sessionKey) != 0) return [];

        try
        {
            var registered = false;
            foreach (var batch in files.Chunk(1000))
            {
                ct.ThrowIfCancellationRequested();
                if (RestartManager.RmRegisterResources(session, (uint)batch.Length, batch, 0, 0, 0, 0) != 0) return [];
                registered = true;
            }

            return registered ? ReadProcesses(session) : [];
        }
        finally
        {
            _ = RestartManager.RmEndSession(session);
        }
    }

    private static unsafe IReadOnlyList<LockingProcess> ReadProcesses(uint session)
    {
        uint count = 0;
        var result = RestartManager.RmGetList(session, out var needed, ref count, null, out _);

        // The process list can grow between calls, so retry a few times.
        for (var attempt = 0; result == RestartManager.ErrorMoreData && attempt < 5; attempt++)
        {
            var buffer = new RestartManager.ProcessInfo[needed];
            count = needed;
            fixed (RestartManager.ProcessInfo* pointer = buffer)
            {
                result = RestartManager.RmGetList(session, out needed, ref count, pointer, out _);
                if (result != 0) continue;

                var found = new Dictionary<int, LockingProcess>();
                for (var i = 0; i < count; i++)
                {
                    var id = pointer[i].ProcessId;
                    var name = new string(pointer[i].AppName);
                    if (string.IsNullOrWhiteSpace(name)) name = ProcessName(id);
                    found[id] = new LockingProcess(id, name);
                }

                return [.. found.Values];
            }
        }

        return [];
    }

    private static string ProcessName(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return process.ProcessName;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return $"PID {id}"; // already exited
        }
    }
}
