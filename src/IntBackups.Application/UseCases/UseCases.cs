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
    public async Task<Execution> ExecuteAsync(Guid taskId, RunType type, CancellationToken ct)
    {
        var task = await tasks.GetAsync(taskId, ct)
            ?? throw new InvalidOperationException($"No existe la tarea {taskId}.");
        var startedAt = clock.Now;
        string? tempDirectory = null;
        string? archiveName = null;
        ArchiveInfo? archive = null;
        string? failureReason = null;
        var results = new List<DestinationResult>();

        try
        {
            try
            {
                failureReason = await WaitForUnlockAsync(task, ct);
                if (failureReason is null)
                {
                    var baseName = ArchiveNaming.BaseName(task.Name, DateOnly.FromDateTime(clock.Now), type);
                    tempDirectory = fileSystem.CreateTempDirectory();
                    archive = await archiver.CreateAsync(task.Sources, tempDirectory, ArchiveNaming.FileName(baseName, 1), ct);
                    archiveName = ArchiveNaming.FileName(baseName, 1);

                    foreach (var destination in task.Destinations)
                        results.Add(await CopyToAsync(destination, task.Name, baseName, archive, ct));
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                failureReason = ex.Message;
            }

            var execution = new Execution(
                Guid.NewGuid(), task.Id, task.Name, startedAt, type, OutcomeRules.Evaluate(results),
                archiveName, archive?.Sha256, results, failureReason);
            await RecordAsync(execution, ct);
            return execution;
        }
        finally
        {
            if (tempDirectory is not null) DeleteTemp(tempDirectory);
        }
    }

    /// <summary>Returns null once the sources are free, or the failure reason if they stay locked.</summary>
    private async Task<string?> WaitForUnlockAsync(BackupTask task, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var locking = await lockDetector.FindLockingProcessesAsync(task.Sources, ct);
            if (locking.Count == 0) return null;

            notifier.AskToCloseProgram(task.Name, locking);
            if (attempt >= lockPolicy.MaxAttempts)
            {
                var programs = string.Join(", ", locking.Select(p => p.DisplayName).Distinct());
                return $"{programs} siguió usando los archivos";
            }

            await delay.WaitAsync(lockPolicy.Interval, ct);
        }
    }

    private async Task<DestinationResult> CopyToAsync(
        string destination, string taskName, string baseName, ArchiveInfo archive, CancellationToken ct)
    {
        DestinationResult Fail(string error) => new(destination, false, null, null, error);

        try
        {
            if (!fileSystem.IsAvailable(destination)) return Fail("no disponible");
            if (fileSystem.FreeBytes(destination) is { } free && free < archive.SizeBytes) return Fail("sin espacio");

            var folder = fileSystem.Combine(destination, ArchiveNaming.FolderName(taskName));
            fileSystem.CreateDirectory(folder);

            var sequence = 1;
            string target;
            do target = fileSystem.Combine(folder, ArchiveNaming.FileName(baseName, sequence++));
            while (fileSystem.FileExists(target));

            await fileSystem.CopyAsync(archive.Path, target, ct);
            var copyHash = await checksum.Sha256Async(target, ct);
            return string.Equals(copyHash, archive.Sha256, StringComparison.OrdinalIgnoreCase)
                ? new(destination, true, target, copyHash, null)
                : Fail("checksum no coincide");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return Fail(ex.Message);
        }
    }

    private async Task RecordAsync(Execution execution, CancellationToken ct)
    {
        await executions.AddAsync(execution, ct);
        if (execution.Outcome != RunOutcome.Success)
        {
            var message = execution.FailureReason is { } reason
                ? Messages.TaskFailed(execution.TaskName, reason)
                : Messages.DestinationsFailed(
                    execution.TaskName,
                    execution.Results.Where(r => !r.Succeeded).Select(r => r.Destination).ToList());
            await notices.AddAsync(
                new Notice(Guid.NewGuid(), execution.TaskId, execution.Id, clock.Now,
                    OutcomeRules.ToLight(execution.Outcome), message, IsRead: false),
                ct);
        }

        notifier.BackupFinished(execution);
    }

    // A temp folder held by another process (e.g. antivirus) must not turn a finished backup into an error.
    private void DeleteTemp(string directory)
    {
        try { fileSystem.DeleteDirectory(directory); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { }
    }
}

/// <summary>RF-001, RF-009: create or edit a task. Persists only when there are no issues.</summary>
public sealed class SaveTask(ITaskRepository tasks)
{
    public async Task<IReadOnlyList<ValidationIssue>> ExecuteAsync(BackupTask task, CancellationToken ct)
    {
        var issues = TaskValidation.Validate(task);
        if (issues.Count == 0) await tasks.SaveAsync(task, ct);
        return issues;
    }
}

/// <summary>RF-002: called by the desktop timer (e.g. every 30 s) with the previous and current tick.</summary>
public sealed class RunDueTasks(ITaskRepository tasks, RunBackup runBackup)
{
    /// <summary>Runs every task whose schedule IsDue(lastTick, now) as RunType.Programado, sequentially,
    /// and returns the executions. One failing task must not stop the others.</summary>
    public async Task<IReadOnlyList<Execution>> ExecuteAsync(DateTime lastTick, DateTime now, CancellationToken ct)
    {
        var runs = new List<Execution>();
        foreach (var task in await tasks.GetAllAsync(ct))
        {
            if (!Schedule.IsDue(task.ScheduledAt, lastTick, now)) continue;
            try
            {
                runs.Add(await runBackup.ExecuteAsync(task.Id, RunType.Programado, ct));
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Only storage or notifier errors reach here; the remaining tasks still have to run.
            }
        }

        return runs;
    }
}

public sealed record TaskStatusView(Guid TaskId, string Name, TimeOnly ScheduledAt, DateTime? LastRunAt, TrafficLight Light);

/// <summary>OverallLight = light of the most recent execution of any task (None when no runs) — used by the tray icon.</summary>
public sealed record DashboardView(IReadOnlyList<TaskStatusView> Tasks, TrafficLight OverallLight, IReadOnlyList<Notice> UnreadNotices);

/// <summary>RF-010..RF-012: main screen data. Tasks sorted by Name (ordinal ignore case).</summary>
public sealed class GetDashboard(ITaskRepository tasks, IExecutionRepository executions, INoticeRepository notices)
{
    public async Task<DashboardView> ExecuteAsync(CancellationToken ct)
    {
        var views = new List<TaskStatusView>();
        foreach (var task in (await tasks.GetAllAsync(ct)).OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
        {
            var latest = await executions.GetLatestAsync(task.Id, ct);
            views.Add(new TaskStatusView(
                task.Id, task.Name, task.ScheduledAt, latest?.StartedAt, OutcomeRules.ToLight(latest?.Outcome)));
        }

        var recent = await executions.GetRecentAsync(1, ct);
        var overall = OutcomeRules.ToLight(recent.Count > 0 ? recent[0].Outcome : null);
        return new DashboardView(views, overall, await notices.GetUnreadAsync(ct));
    }
}

public sealed class MarkNoticeRead(INoticeRepository notices)
{
    public Task ExecuteAsync(Guid noticeId, CancellationToken ct) => notices.MarkReadAsync(noticeId, ct);
}
