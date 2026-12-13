using IntBackups.Application.Ports;
using IntBackups.Domain;

namespace IntBackups.Application.Tests;

public sealed class InMemoryStore : ITaskRepository, IExecutionRepository, INoticeRepository
{
    public readonly List<BackupTask> Tasks = [];
    public readonly List<Execution> Executions = [];
    public readonly List<Notice> Notices = [];

    public Task<IReadOnlyList<BackupTask>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<BackupTask>>(Tasks.ToList());
    public Task<BackupTask?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult(Tasks.FirstOrDefault(t => t.Id == id));
    public Task SaveAsync(BackupTask task, CancellationToken ct) { Tasks.RemoveAll(t => t.Id == task.Id); Tasks.Add(task); return Task.CompletedTask; }
    public Task DeleteAsync(Guid id, CancellationToken ct) { Tasks.RemoveAll(t => t.Id == id); return Task.CompletedTask; }

    public Task AddAsync(Execution execution, CancellationToken ct) { Executions.Add(execution); return Task.CompletedTask; }
    public Task<Execution?> GetLatestAsync(Guid taskId, CancellationToken ct) =>
        Task.FromResult(Executions.Where(e => e.TaskId == taskId).OrderByDescending(e => e.StartedAt).FirstOrDefault());
    public Task<IReadOnlyList<Execution>> GetRecentAsync(int count, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Execution>>(Executions.OrderByDescending(e => e.StartedAt).Take(count).ToList());

    public Task AddAsync(Notice notice, CancellationToken ct) { Notices.Add(notice); return Task.CompletedTask; }
    public Task<IReadOnlyList<Notice>> GetUnreadAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Notice>>(Notices.Where(n => !n.IsRead).OrderByDescending(n => n.CreatedAt).ToList());
    public Task MarkReadAsync(Guid noticeId, CancellationToken ct)
    {
        var i = Notices.FindIndex(n => n.Id == noticeId);
        if (i >= 0) Notices[i] = Notices[i] with { IsRead = true };
        return Task.CompletedTask;
    }
}

/// <summary>Paths are Windows-style strings; files map path → content hash.</summary>
public sealed class FakeFileSystem : IFileSystem
{
    public readonly Dictionary<string, string> Files = new(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> Unavailable = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, long?> Free = new(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> FailCopy = new(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> CorruptCopy = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> CreatedTemp = [];
    public readonly List<string> Deleted = [];
    public readonly List<string> Directories = [];

    private static bool Under(string path, string root) => path.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    public bool IsAvailable(string destinationRoot) => !Unavailable.Contains(destinationRoot);
    public bool FileExists(string path) => Files.ContainsKey(path);
    public long? FreeBytes(string destinationRoot) => Free.TryGetValue(destinationRoot, out var f) ? f : null;
    public void CreateDirectory(string path) => Directories.Add(path);

    public Task CopyAsync(string sourceFile, string destinationFile, CancellationToken ct)
    {
        if (FailCopy.Any(r => Under(destinationFile, r))) throw new IOException("acceso denegado");
        if (Files.ContainsKey(destinationFile)) throw new IOException("ya existe");
        Files[destinationFile] = CorruptCopy.Any(r => Under(destinationFile, r)) ? "corrupt" : Files[sourceFile];
        return Task.CompletedTask;
    }

    public string Combine(params string[] parts) => string.Join("\\", parts.Select((p, i) => i == 0 ? p.TrimEnd('\\') : p.Trim('\\')));
    public string CreateTempDirectory() { var d = $@"T:\tmp\{CreatedTemp.Count + 1}"; CreatedTemp.Add(d); return d; }
    public void DeleteDirectory(string path) => Deleted.Add(path);
}

public sealed class FakeArchiver(FakeFileSystem fs) : IArchiver
{
    public Exception? Throw;
    public readonly List<(IReadOnlyList<string> Sources, string Dir, string File)> Calls = [];
    public const string Hash = "0123abcd";

    public Task<ArchiveInfo> CreateAsync(IReadOnlyList<string> sources, string workingDirectory, string fileName, CancellationToken ct)
    {
        Calls.Add((sources, workingDirectory, fileName));
        if (Throw is not null) throw Throw;
        var path = fs.Combine(workingDirectory, fileName);
        fs.Files[path] = Hash;
        return Task.FromResult(new ArchiveInfo(path, Hash, 1000));
    }
}

public sealed class FakeChecksum(FakeFileSystem fs) : IChecksum
{
    public Task<string> Sha256Async(string path, CancellationToken ct) => Task.FromResult(fs.Files[path]);
}

public sealed class FakeLockDetector : ILockDetector
{
    /// <summary>Locked for the first N checks.</summary>
    public int LockedChecks;
    public int Checks;
    public Task<IReadOnlyList<LockingProcess>> FindLockingProcessesAsync(IReadOnlyList<string> sources, CancellationToken ct)
    {
        Checks++;
        IReadOnlyList<LockingProcess> r = Checks <= LockedChecks ? [new LockingProcess(42, "World Office")] : [];
        return Task.FromResult(r);
    }
}

public sealed class FakeNotifier : IUserNotifier
{
    public readonly List<string> AskedToClose = [];
    public readonly List<Execution> Finished = [];
    public void AskToCloseProgram(string taskName, IReadOnlyList<LockingProcess> processes) => AskedToClose.AddRange(processes.Select(p => p.DisplayName));
    public void BackupFinished(Execution execution) => Finished.Add(execution);
}

public sealed class FakeClock(DateTime now) : IClock
{
    public DateTime Now { get; set; } = now;
}

public sealed class FakeDelay : IDelay
{
    public readonly List<TimeSpan> Waits = [];
    public Task WaitAsync(TimeSpan duration, CancellationToken ct) { Waits.Add(duration); return Task.CompletedTask; }
}
