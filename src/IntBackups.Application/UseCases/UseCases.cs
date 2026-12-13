using IntBackups.Application.Ports;
using IntBackups.Domain;

namespace IntBackups.Application.UseCases;

// FROZEN SIGNATURES. Bodies are implemented by the `core` agent (tasks T04-T07).

/// <summary>Lock retry policy: check, and while locked notify + wait Interval, up to MaxAttempts checks in total.
/// Default: every 5 minutes for 30 minutes (7 checks: t=0,5,...,30).</summary>
public sealed record LockRetryPolicy(TimeSpan Interval, int MaxAttempts)
{
    public static LockRetryPolicy Default { get; } = new(TimeSpan.FromMinutes(5), 7);
}

/// <summary>RF-003..RF-008, RF-014. Driving port for both manual and scheduled runs.</summary>
public sealed class RunBackup(
    ITaskRepository tasks,
    IExecutionRepository executions,
    INoticeRepository notices,
    IArchiver archiver,
    IFileSystem fileSystem,
    IChecksum checksum,
    ILockDetector lockDetector,
    IUserNotifier notifier,
    IClock clock,
    IDelay delay,
    LockRetryPolicy lockPolicy)
{
    /// <summary>
    /// 1. Load task (unknown id → InvalidOperationException).
    /// 2. Lock check per LockRetryPolicy; each locked check calls notifier.AskToCloseProgram. Still locked
    ///    after the last check → Failed execution, FailureReason mentions the program name(s).
    /// 3. Archive once into a temp directory with ArchiveNaming.BaseName(task.Name, DateOnly(clock.Now), type).
    ///    Archive exception → Failed execution with the exception message as FailureReason.
    /// 4. Per destination, in order, isolated from each other's failures:
    ///    unavailable → fail "no disponible"; FreeBytes known and &lt; archive size → fail "sin espacio";
    ///    folder = {dest}/{FolderName}; file name = lowest sequence whose file does not exist (never overwrite);
    ///    copy; re-hash the copy; mismatch → fail "checksum no coincide"; copy exception → fail with its message.
    /// 5. Outcome = OutcomeRules.Evaluate. Every destination uses the same archive file name (unless a
    ///    pre-existing file forced a higher sequence there).
    /// 6. Save the execution; non-Success → add an unread Notice (Messages.DestinationsFailed / TaskFailed);
    ///    always call notifier.BackupFinished; always delete the temp directory.
    /// </summary>
    public Task<Execution> ExecuteAsync(Guid taskId, RunType type, CancellationToken ct) => throw new NotImplementedException();
}

/// <summary>RF-001, RF-009: create or edit a task. Persists only when there are no issues.</summary>
public sealed class SaveTask(ITaskRepository tasks)
{
    public Task<IReadOnlyList<ValidationIssue>> ExecuteAsync(BackupTask task, CancellationToken ct) => throw new NotImplementedException();
}

/// <summary>RF-002: called by the desktop timer (e.g. every 30 s) with the previous and current tick.</summary>
public sealed class RunDueTasks(ITaskRepository tasks, RunBackup runBackup)
{
    /// <summary>Runs every task whose schedule IsDue(lastTick, now) as RunType.Programado, sequentially,
    /// and returns the executions. One failing task must not stop the others.</summary>
    public Task<IReadOnlyList<Execution>> ExecuteAsync(DateTime lastTick, DateTime now, CancellationToken ct) => throw new NotImplementedException();
}

public sealed record TaskStatusView(Guid TaskId, string Name, TimeOnly ScheduledAt, DateTime? LastRunAt, TrafficLight Light);

/// <summary>OverallLight = light of the most recent execution of any task (None when no runs) — used by the tray icon.</summary>
public sealed record DashboardView(IReadOnlyList<TaskStatusView> Tasks, TrafficLight OverallLight, IReadOnlyList<Notice> UnreadNotices);

/// <summary>RF-010..RF-012: main screen data. Tasks sorted by Name (ordinal ignore case).</summary>
public sealed class GetDashboard(ITaskRepository tasks, IExecutionRepository executions, INoticeRepository notices)
{
    public Task<DashboardView> ExecuteAsync(CancellationToken ct) => throw new NotImplementedException();
}

public sealed class MarkNoticeRead(INoticeRepository notices)
{
    public Task ExecuteAsync(Guid noticeId, CancellationToken ct) => notices.MarkReadAsync(noticeId, ct);
}
