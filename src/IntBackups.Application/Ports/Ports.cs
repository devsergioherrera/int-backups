using IntBackups.Domain;

namespace IntBackups.Application.Ports;

// FROZEN CONTRACT: driven ports. Adapters live in IntBackups.Infrastructure (and Desktop for UI ports).

public interface ITaskRepository
{
    Task<IReadOnlyList<BackupTask>> GetAllAsync(CancellationToken ct);
    Task<BackupTask?> GetAsync(Guid id, CancellationToken ct);
    /// <summary>Insert or replace by Id.</summary>
    Task SaveAsync(BackupTask task, CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
}

public interface IExecutionRepository
{
    Task AddAsync(Execution execution, CancellationToken ct);
    Task<Execution?> GetLatestAsync(Guid taskId, CancellationToken ct);
    /// <summary>Most recent first.</summary>
    Task<IReadOnlyList<Execution>> GetRecentAsync(int count, CancellationToken ct);
}

public interface INoticeRepository
{
    Task AddAsync(Notice notice, CancellationToken ct);
    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<Notice>> GetUnreadAsync(CancellationToken ct);
    Task MarkReadAsync(Guid noticeId, CancellationToken ct);
}

public sealed record ArchiveInfo(string Path, string Sha256, long SizeBytes);

public interface IArchiver
{
    /// <summary>Zips every source folder (each as a top-level entry named after the folder) into
    /// {workingDirectory}/{fileName} and returns its SHA-256 (lowercase hex).</summary>
    Task<ArchiveInfo> CreateAsync(IReadOnlyList<string> sources, string workingDirectory, string fileName, CancellationToken ct);
}

public interface IFileSystem
{
    /// <summary>False when the drive/folder root is unreachable (e.g. external disk unplugged).</summary>
    bool IsAvailable(string destinationRoot);
    bool FileExists(string path);
    /// <summary>Free bytes on the volume, or null when unknown (e.g. network/cloud folder).</summary>
    long? FreeBytes(string destinationRoot);
    void CreateDirectory(string path);
    Task CopyAsync(string sourceFile, string destinationFile, CancellationToken ct);
    string Combine(params string[] parts);
    string CreateTempDirectory();
    void DeleteDirectory(string path);
}

public interface IChecksum
{
    /// <summary>Lowercase hex SHA-256.</summary>
    Task<string> Sha256Async(string path, CancellationToken ct);
}

public sealed record LockingProcess(int ProcessId, string DisplayName);

public interface ILockDetector
{
    Task<IReadOnlyList<LockingProcess>> FindLockingProcessesAsync(IReadOnlyList<string> sources, CancellationToken ct);
}

public interface IUserNotifier
{
    /// <summary>RF-007: app-owned notification asking to close the program(s).</summary>
    void AskToCloseProgram(string taskName, IReadOnlyList<LockingProcess> processes);
    void BackupFinished(Execution execution);
}

public interface IClock
{
    DateTime Now { get; }
}

public interface IDelay
{
    Task WaitAsync(TimeSpan duration, CancellationToken ct);
}
