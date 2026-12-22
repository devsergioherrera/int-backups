using IntBackups.Application.Ports;
using IntBackups.Application.Tests;
using IntBackups.Application.UseCases;
using IntBackups.Domain;

namespace IntBackups.Presentation.Tests;

[Trait("Task", "T15")]
public sealed class PresentationTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 18, 0, 0);

    private readonly InMemoryStore _store = new();
    private readonly FakeFileSystem _fs = new();
    private readonly FakeLockDetector _locks = new();
    private readonly GatedDelay _delay = new();
    private readonly FakeClock _clock = new(Now);
    private readonly List<string> _shown = [];

    /// <summary>Holds the lock-retry wait open so a backup can be observed while it runs.</summary>
    private sealed class GatedDelay : IDelay
    {
        public readonly TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task WaitAsync(TimeSpan duration, CancellationToken ct)
        {
            Entered.TrySetResult();
            return Release.Task;
        }
    }

    private MainViewModel Main()
    {
        var runBackup = new RunBackup(
            _store, _store, _store, new FakeArchiver(_fs), _fs, new FakeChecksum(_fs), _locks,
            new BannerNotifier((_, message) => _shown.Add(message)), _clock, _delay, LockRetryPolicy.Default);
        return new MainViewModel(
            new GetDashboard(_store, _store, _store), runBackup, new RunDueTasks(_store, runBackup),
            new MarkNoticeRead(_store), new GetTask(_store), new DeleteTask(_store), new GetRecentExecutions(_store), _clock);
    }

    private BackupTask AddTask(string name)
    {
        var task = new BackupTask(Guid.NewGuid(), name, [@"C:\Datos"], [@"E:\", @"F:\"], new TimeOnly(18, 0));
        _store.Tasks.Add(task);
        return task;
    }

    private void AddRun(BackupTask task, RunOutcome outcome, DateTime at) => _store.Executions.Add(new Execution(
        Guid.NewGuid(), task.Id, task.Name, at, RunType.Programado, outcome, "x.zip", "abc", [], null));

    [Fact]
    public async Task MainViewModel_lists_tasks_with_light_colors()
    {
        AddRun(AddTask("A"), RunOutcome.Success, Now);
        AddRun(AddTask("B"), RunOutcome.CompletedWithWarnings, Now);
        AddRun(AddTask("C"), RunOutcome.Failed, Now);
        AddTask("D");
        var main = Main();

        await main.RefreshAsync();

        Assert.Equal(["A", "B", "C", "D"], main.Tasks.Select(t => t.Name));
        Assert.Equal(["#2E7D32", "#F9A825", "#C62828", "#9E9E9E"], main.Tasks.Select(t => t.ColorHex));
    }

    [Fact]
    public async Task BackupNow_runs_selected_task_as_manual_in_one_command()
    {
        AddTask("A");
        var chosen = AddTask("B");
        var main = Main();
        await main.RefreshAsync();
        main.SelectedTask = main.Tasks.Single(t => t.Id == chosen.Id);

        await main.BackupNowCommand.ExecuteAsync(null);

        var run = Assert.Single(_store.Executions);
        Assert.Equal((chosen.Id, RunType.Manual, RunOutcome.Success), (run.TaskId, run.Type, run.Outcome));
        Assert.Equal(chosen.Id, main.SelectedTask?.Id);
    }

    [Fact]
    public async Task BackupNow_is_disabled_without_selection_and_while_running()
    {
        AddTask("A");
        AddTask("B");
        _locks.LockedChecks = 1;
        var main = Main();
        await main.RefreshAsync();
        Assert.False(main.BackupNowCommand.CanExecute(null));

        main.SelectedTask = main.Tasks[0];
        Assert.True(main.BackupNowCommand.CanExecute(null));

        var running = main.BackupNowCommand.ExecuteAsync(null);
        await _delay.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(main.BackupNowCommand.CanExecute(null));

        _delay.Release.SetResult();
        await running;
        Assert.True(main.BackupNowCommand.CanExecute(null));
    }

    [Fact]
    public async Task Unread_notices_panel_shows_messages_and_mark_read_removes_them()
    {
        var notice = new Notice(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now, TrafficLight.Yellow, "Falló E:\\", false);
        _store.Notices.Add(notice);
        var main = Main();
        await main.RefreshAsync();
        Assert.Equal("Falló E:\\", Assert.Single(main.Notices).Message);

        await main.MarkNoticeReadCommand.ExecuteAsync(notice.Id);

        Assert.Empty(main.Notices);
    }

    [Fact]
    public async Task Tray_state_follows_overall_light()
    {
        var task = AddTask("A");
        var main = Main();
        await main.RefreshAsync();
        Assert.Equal("tray-none", main.TrayIconKey);

        foreach (var (outcome, key, minute) in new[]
        {
            (RunOutcome.Success, "tray-green", 1),
            (RunOutcome.CompletedWithWarnings, "tray-yellow", 2),
            (RunOutcome.Failed, "tray-red", 3),
        })
        {
            AddRun(task, outcome, Now.AddMinutes(minute));
            await main.RefreshAsync();
            Assert.Equal(key, main.TrayIconKey);
        }
    }

    [Fact]
    public void TaskEditor_shows_destination_inside_source_warning()
    {
        var editor = new TaskEditorViewModel(new SaveTask(_store)) { Name = "WO" };
        editor.AddSource(@"C:\Datos");
        editor.AddDestination(@"E:\");
        Assert.Equal("", editor.Warning);

        editor.AddDestination(@"C:\Datos\copia");

        Assert.Contains("dentro de la carpeta que se respalda", editor.Warning);
    }

    [Fact]
    public async Task TaskEditor_allows_any_number_of_destinations()
    {
        var editor = new TaskEditorViewModel(new SaveTask(_store)) { Name = "WO" };
        editor.AddSource(@"C:\Datos");
        for (var i = 1; i <= 12; i++) editor.AddDestination($@"D:\copia{i}");

        Assert.True(await editor.SaveAsync());

        Assert.Equal(12, Assert.Single(_store.Tasks).Destinations.Count);
    }

    [Fact]
    public async Task Technical_details_are_hidden_by_default()
    {
        AddTask("A");
        var main = Main();
        await main.RefreshAsync();
        main.SelectedTask = main.Tasks[0];
        await main.BackupNowCommand.ExecuteAsync(null);

        Assert.False(main.IsDetailsVisible);
        Assert.Empty(main.Details);
        Assert.DoesNotContain(FakeArchiver.Hash, main.Tasks[0].Summary);

        await main.ToggleDetailsCommand.ExecuteAsync(null);

        Assert.True(main.IsDetailsVisible);
        Assert.Contains(FakeArchiver.Hash, Assert.Single(main.Details));
    }

    [Fact]
    public void Lock_prompt_text_is_spanish()
    {
        new BannerNotifier((_, message) => _shown.Add(message))
            .AskToCloseProgram("WO", [new LockingProcess(42, "World Office")]);

        Assert.Equal("Cierra World Office para que se ejecute el respaldo", Assert.Single(_shown));
    }
}
