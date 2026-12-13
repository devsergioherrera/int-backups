using IntBackups.Application.Ports;
using IntBackups.Domain;

namespace IntBackups.Infrastructure;

// FROZEN CLASS NAMES AND CONSTRUCTORS. Bodies are implemented by the `infra` agent (tasks T08-T12).
// Agents may split these into separate files; names, namespaces and constructors must stay.

/// <summary>T08. Persists to {dataDirectory}/tasks.json, executions.json, notices.json (System.Text.Json, UTF-8, indented).
/// Writes are atomic (write temp file, then File.Move overwrite). A missing file means an empty list.</summary>
public sealed class JsonStore(string dataDirectory) : ITaskRepository, IExecutionRepository, INoticeRepository
{
    public string DataDirectory { get; } = dataDirectory;

    public Task<IReadOnlyList<BackupTask>> GetAllAsync(CancellationToken ct) => throw new NotImplementedException();
    public Task<BackupTask?> GetAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
    public Task SaveAsync(BackupTask task, CancellationToken ct) => throw new NotImplementedException();
    public Task DeleteAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();

    public Task AddAsync(Execution execution, CancellationToken ct) => throw new NotImplementedException();
    public Task<Execution?> GetLatestAsync(Guid taskId, CancellationToken ct) => throw new NotImplementedException();
    public Task<IReadOnlyList<Execution>> GetRecentAsync(int count, CancellationToken ct) => throw new NotImplementedException();

    public Task AddAsync(Notice notice, CancellationToken ct) => throw new NotImplementedException();
    public Task<IReadOnlyList<Notice>> GetUnreadAsync(CancellationToken ct) => throw new NotImplementedException();
    public Task MarkReadAsync(Guid noticeId, CancellationToken ct) => throw new NotImplementedException();
}

/// <summary>T09. System.IO.Compression, CompressionLevel.Optimal. Each source folder becomes a top-level
/// directory named after the folder; relative paths use '/'.</summary>
public sealed class ZipArchiver(IChecksum checksum) : IArchiver
{
    public Task<ArchiveInfo> CreateAsync(IReadOnlyList<string> sources, string workingDirectory, string fileName, CancellationToken ct)
        => throw new NotImplementedException();
}

/// <summary>T09.</summary>
public sealed class Sha256Checksum : IChecksum
{
    public Task<string> Sha256Async(string path, CancellationToken ct) => throw new NotImplementedException();
}

/// <summary>T10. Real file system. CopyAsync writes to "{dest}.partial" then renames, and never overwrites an existing file
/// (throws IOException). FreeBytes uses DriveInfo; returns null for UNC paths or on error.</summary>
public sealed class LocalFileSystem : IFileSystem
{
    public bool IsAvailable(string destinationRoot) => throw new NotImplementedException();
    public bool FileExists(string path) => throw new NotImplementedException();
    public long? FreeBytes(string destinationRoot) => throw new NotImplementedException();
    public void CreateDirectory(string path) => throw new NotImplementedException();
    public Task CopyAsync(string sourceFile, string destinationFile, CancellationToken ct) => throw new NotImplementedException();
    public string Combine(params string[] parts) => throw new NotImplementedException();
    public string CreateTempDirectory() => throw new NotImplementedException();
    public void DeleteDirectory(string path) => throw new NotImplementedException();
}

/// <summary>T11. Windows Restart Manager (rstrtmgr.dll: RmStartSession, RmRegisterResources, RmGetList, RmEndSession)
/// over every file under the sources. Returns distinct processes; DisplayName = RM_PROCESS_INFO.strAppName
/// (fallback: process name). On non-Windows returns an empty list.</summary>
public sealed class RestartManagerLockDetector : ILockDetector
{
    public Task<IReadOnlyList<LockingProcess>> FindLockingProcessesAsync(IReadOnlyList<string> sources, CancellationToken ct)
        => throw new NotImplementedException();
}

/// <summary>T12.</summary>
public sealed class SystemClock : IClock
{
    public DateTime Now => throw new NotImplementedException();
}

/// <summary>T12.</summary>
public sealed class TaskDelay : IDelay
{
    public Task WaitAsync(TimeSpan duration, CancellationToken ct) => throw new NotImplementedException();
}
