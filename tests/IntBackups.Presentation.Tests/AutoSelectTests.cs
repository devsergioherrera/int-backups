using IntBackups.Application.Tests;
using IntBackups.Application.UseCases;
using IntBackups.Domain;

namespace IntBackups.Presentation.Tests;

[Trait("Task", "T15")]
public sealed class AutoSelectTests
{
    [Fact]
    public async Task BackupNow_autoselects_single_task()
    {
        var store = new InMemoryStore();
        var fs = new FakeFileSystem();
        var clock = new FakeClock(new DateTime(2026, 12, 13, 18, 0, 0));
        var runBackup = new RunBackup(
            store, store, store, new FakeArchiver(fs), fs, new FakeChecksum(fs), new FakeLockDetector(),
            new FakeNotifier(), clock, new FakeDelay(), LockRetryPolicy.Default);
        var main = new MainViewModel(
            new GetDashboard(store, store, store), runBackup, new RunDueTasks(store, runBackup),
            new MarkNoticeRead(store), new GetTask(store), new DeleteTask(store), new GetRecentExecutions(store), clock);
        var task = new BackupTask(Guid.NewGuid(), "A", [@"C:\Datos"], [@"E:\"], new TimeOnly(18, 0));
        store.Tasks.Add(task);

        await main.RefreshAsync();

        Assert.Equal(task.Id, main.SelectedTask?.Id);
        Assert.True(main.BackupNowCommand.CanExecute(null));

        store.Tasks.Add(task with { Id = Guid.NewGuid(), Name = "B" });
        main.SelectedTask = null;
        await main.RefreshAsync();

        Assert.Null(main.SelectedTask);
    }
}
