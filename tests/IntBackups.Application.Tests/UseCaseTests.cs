using IntBackups.Application.UseCases;
using IntBackups.Domain;

namespace IntBackups.Application.Tests;

public abstract class RunBackupFixture
{
    protected readonly InMemoryStore Store = new();
    protected readonly FakeFileSystem Fs = new();
    protected readonly FakeArchiver Archiver;
    protected readonly FakeLockDetector Locks = new();
    protected readonly FakeNotifier Notifier = new();
    protected readonly FakeClock Clock = new(new DateTime(2026, 12, 13, 18, 0, 5));
    protected readonly FakeDelay Delay = new();
    protected readonly BackupTask Wo = new(Guid.NewGuid(), "WorldOffice", [@"C:\WO\Datos"], [@"D:\Copias", @"E:\", @"F:\Nube"], new TimeOnly(18, 0));

    protected RunBackupFixture()
    {
        Archiver = new FakeArchiver(Fs);
        Store.Tasks.Add(Wo);
    }

    protected RunBackup Sut() => new(Store, Store, Store, Archiver, Fs, new FakeChecksum(Fs), Locks, Notifier, Clock, Delay, LockRetryPolicy.Default);
}

[Trait("Task", "T04")]
public class RunBackupHappyPathTests : RunBackupFixture
{
    [Fact]
    public async Task Scheduled_run_copies_same_named_archive_to_every_destination()
    {
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);

        Assert.Equal(RunOutcome.Success, e.Outcome);
        Assert.Equal("WorldOffice_2026-12-13_programado.zip", e.ArchiveName);
        Assert.Equal(new[] { @"D:\Copias\WorldOffice\WorldOffice_2026-12-13_programado.zip", @"E:\WorldOffice\WorldOffice_2026-12-13_programado.zip", @"F:\Nube\WorldOffice\WorldOffice_2026-12-13_programado.zip" },
            e.Results.Select(r => r.ArchivePath).ToArray());
        Assert.All(e.Results, r => Assert.Equal(FakeArchiver.Hash, r.Sha256));
        Assert.Equal(FakeArchiver.Hash, e.SourceSha256);
        Assert.Single(Archiver.Calls);
        Assert.Equal(Wo.Sources, Archiver.Calls[0].Sources);
    }

    [Fact]
    public async Task Manual_run_uses_manual_suffix()
    {
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Manual, default);
        Assert.Equal("WorldOffice_2026-12-13_manual.zip", e.ArchiveName);
        Assert.Equal(RunType.Manual, e.Type);
    }

    [Fact]
    public async Task Success_is_saved_notified_and_creates_no_notice()
    {
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Manual, default);
        Assert.Same(e, Assert.Single(Store.Executions));
        Assert.Same(e, Assert.Single(Notifier.Finished));
        Assert.Empty(Store.Notices);
        Assert.Equal(Wo.Id, e.TaskId);
        Assert.Equal("WorldOffice", e.TaskName);
        Assert.Equal(Clock.Now, e.StartedAt);
    }

    [Fact]
    public async Task Temp_directory_is_deleted()
    {
        await Sut().ExecuteAsync(Wo.Id, RunType.Manual, default);
        Assert.Equal(Fs.CreatedTemp, Fs.Deleted);
    }

    [Fact]
    public async Task Unknown_task_throws() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => Sut().ExecuteAsync(Guid.NewGuid(), RunType.Manual, default));
}

[Trait("Task", "T05")]
public class RunBackupFailureTests : RunBackupFixture
{
    [Fact]
    public async Task Unavailable_destination_does_not_stop_others()
    {
        Fs.Unavailable.Add(@"E:\");
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);

        Assert.Equal(RunOutcome.CompletedWithWarnings, e.Outcome);
        Assert.Equal(new[] { true, false, true }, e.Results.Select(r => r.Succeeded).ToArray());
        Assert.Contains("no disponible", e.Results[1].Error);
        var notice = Assert.Single(Store.Notices);
        Assert.False(notice.IsRead);
        Assert.Equal(TrafficLight.Yellow, notice.Light);
        Assert.Equal(Messages.DestinationsFailed("WorldOffice", [@"E:\"]), notice.Message);
        Assert.Equal(e.Id, notice.ExecutionId);
    }

    [Fact]
    public async Task Full_destination_fails_only_that_destination()
    {
        Fs.Free[@"D:\Copias"] = 10;
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);
        Assert.Equal(RunOutcome.CompletedWithWarnings, e.Outcome);
        Assert.Contains("sin espacio", e.Results[0].Error);
        Assert.False(Fs.FileExists(@"D:\Copias\WorldOffice\WorldOffice_2026-12-13_programado.zip"));
    }

    [Fact]
    public async Task Checksum_mismatch_marks_destination_failed()
    {
        Fs.CorruptCopy.Add(@"F:\Nube");
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);
        Assert.False(e.Results[2].Succeeded);
        Assert.Contains("checksum no coincide", e.Results[2].Error);
    }

    [Fact]
    public async Task Copy_exception_is_isolated()
    {
        Fs.FailCopy.Add(@"D:\Copias");
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);
        Assert.Equal(new[] { false, true, true }, e.Results.Select(r => r.Succeeded).ToArray());
        Assert.Contains("acceso denegado", e.Results[0].Error);
    }

    [Fact]
    public async Task All_destinations_failing_is_red()
    {
        Fs.Unavailable.UnionWith([@"D:\Copias", @"E:\", @"F:\Nube"]);
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);
        Assert.Equal(RunOutcome.Failed, e.Outcome);
        Assert.Equal(TrafficLight.Red, Assert.Single(Store.Notices).Light);
    }

    [Fact]
    public async Task Never_overwrites_an_existing_backup()
    {
        const string existing = @"E:\WorldOffice\WorldOffice_2026-12-13_manual.zip";
        Fs.Files[existing] = "old-good-backup";
        Fs.Files[@"E:\WorldOffice\WorldOffice_2026-12-13_manual_2.zip"] = "older";

        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Manual, default);

        Assert.Equal("old-good-backup", Fs.Files[existing]);
        Assert.Equal(@"E:\WorldOffice\WorldOffice_2026-12-13_manual_3.zip", e.Results[1].ArchivePath);
        Assert.Equal(@"D:\Copias\WorldOffice\WorldOffice_2026-12-13_manual.zip", e.Results[0].ArchivePath);
        Assert.Equal(RunOutcome.Success, e.Outcome);
    }

    [Fact]
    public async Task Archive_failure_is_a_red_execution_with_reason()
    {
        Archiver.Throw = new IOException("origen no encontrado");
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Manual, default);
        Assert.Equal(RunOutcome.Failed, e.Outcome);
        Assert.Contains("origen no encontrado", e.FailureReason);
        Assert.Equal(Messages.TaskFailed("WorldOffice", e.FailureReason!), Assert.Single(Store.Notices).Message);
        Assert.Single(Notifier.Finished);
        Assert.Equal(Fs.CreatedTemp, Fs.Deleted);
    }
}

[Trait("Task", "T06")]
public class RunBackupLockTests : RunBackupFixture
{
    [Fact]
    public async Task Asks_to_close_program_then_runs_when_closed()
    {
        Locks.LockedChecks = 2;
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);

        Assert.Equal(RunOutcome.Success, e.Outcome);
        Assert.Equal(new[] { "World Office", "World Office" }, Notifier.AskedToClose);
        Assert.Equal(new[] { TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5) }, Delay.Waits);
    }

    [Fact]
    public async Task Still_locked_after_30_minutes_is_red()
    {
        Locks.LockedChecks = int.MaxValue;
        var e = await Sut().ExecuteAsync(Wo.Id, RunType.Programado, default);

        Assert.Equal(RunOutcome.Failed, e.Outcome);
        Assert.Equal(7, Locks.Checks);
        Assert.Equal(TimeSpan.FromMinutes(30), Delay.Waits.Aggregate(TimeSpan.Zero, (a, b) => a + b));
        Assert.Contains("World Office", e.FailureReason);
        Assert.Empty(Archiver.Calls);
        Assert.Equal(TrafficLight.Red, Assert.Single(Store.Notices).Light);
    }

    [Fact]
    public async Task No_lock_means_no_prompt_and_no_wait()
    {
        await Sut().ExecuteAsync(Wo.Id, RunType.Manual, default);
        Assert.Empty(Notifier.AskedToClose);
        Assert.Empty(Delay.Waits);
    }
}

[Trait("Task", "T07")]
public class TaskManagementAndDashboardTests : RunBackupFixture
{
    [Fact]
    public async Task SaveTask_persists_valid_task()
    {
        var t = Wo with { Id = Guid.NewGuid(), Name = "Fotos" };
        Assert.Empty(await new SaveTask(Store).ExecuteAsync(t, default));
        Assert.Contains(Store.Tasks, x => x.Id == t.Id);
    }

    [Fact]
    public async Task SaveTask_rejects_destination_inside_source()
    {
        var t = Wo with { Id = Guid.NewGuid(), Destinations = [@"C:\WO\Datos\copias"] };
        var issues = await new SaveTask(Store).ExecuteAsync(t, default);
        Assert.Contains(issues, i => i.Code == ValidationCode.DestinationInsideSource);
        Assert.DoesNotContain(Store.Tasks, x => x.Id == t.Id);
    }

    [Fact]
    public async Task RunDueTasks_runs_only_due_tasks_as_scheduled()
    {
        var later = Wo with { Id = Guid.NewGuid(), Name = "Otra", ScheduledAt = new TimeOnly(21, 0) };
        Store.Tasks.Add(later);
        var runs = await new RunDueTasks(Store, Sut()).ExecuteAsync(new DateTime(2026, 12, 13, 17, 59, 40), new DateTime(2026, 12, 13, 18, 0, 10), default);

        var e = Assert.Single(runs);
        Assert.Equal(Wo.Id, e.TaskId);
        Assert.Equal(RunType.Programado, e.Type);
    }

    [Fact]
    public async Task RunDueTasks_continues_after_a_failing_task()
    {
        var broken = Wo with { Id = Guid.NewGuid(), Name = "A-Rota", Destinations = [@"X:\"] };
        Store.Tasks.Insert(0, broken);
        Fs.Unavailable.Add(@"X:\");
        var runs = await new RunDueTasks(Store, Sut()).ExecuteAsync(new DateTime(2026, 12, 13, 17, 59, 40), new DateTime(2026, 12, 13, 18, 0, 10), default);
        Assert.Equal(2, runs.Count);
    }

    [Fact]
    public async Task Dashboard_shows_lights_overall_and_unread_notices()
    {
        var other = Wo with { Id = Guid.NewGuid(), Name = "Contabilidad", Destinations = [@"D:\Copias", @"E:\"] };
        var never = Wo with { Id = Guid.NewGuid(), Name = "nunca" };
        Store.Tasks.Add(other);
        Store.Tasks.Add(never);

        Fs.Unavailable.UnionWith([@"D:\Copias", @"E:\", @"F:\Nube"]);
        await Sut().ExecuteAsync(Wo.Id, RunType.Manual, default);
        Clock.Now = Clock.Now.AddMinutes(1);
        Fs.Unavailable.Clear();
        Fs.Unavailable.Add(@"E:\");
        await Sut().ExecuteAsync(other.Id, RunType.Manual, default);

        var view = await new GetDashboard(Store, Store, Store).ExecuteAsync(default);

        Assert.Equal(new[] { "Contabilidad", "nunca", "WorldOffice" }, view.Tasks.Select(t => t.Name).ToArray());
        Assert.Equal(new[] { TrafficLight.Yellow, TrafficLight.None, TrafficLight.Red }, view.Tasks.Select(t => t.Light).ToArray());
        Assert.Equal(TrafficLight.Yellow, view.OverallLight);
        Assert.Equal(2, view.UnreadNotices.Count);
        Assert.Null(view.Tasks[1].LastRunAt);

        await new MarkNoticeRead(Store).ExecuteAsync(view.UnreadNotices[0].Id, default);
        Assert.Single((await new GetDashboard(Store, Store, Store).ExecuteAsync(default)).UnreadNotices);
    }
}
