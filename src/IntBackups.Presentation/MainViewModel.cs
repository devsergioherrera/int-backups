using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntBackups.Application.Ports;
using IntBackups.Application.UseCases;
using IntBackups.Domain;

namespace IntBackups.Presentation;

/// <summary>Main screen (RF-010..RF-013): task list, one backup button, unread notices, details on demand.
/// All members must be used from the UI thread; backups themselves run on the thread pool.</summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly GetDashboard _dashboard;
    private readonly RunBackup _runBackup;
    private readonly RunDueTasks _runDueTasks;
    private readonly MarkNoticeRead _markNoticeRead;
    private readonly GetTask _getTask;
    private readonly DeleteTask _deleteTask;
    private readonly GetRecentExecutions _recentExecutions;
    private readonly IClock _clock;
    private DateTime _lastTick;
    private TaskItem? _selectedTask;
    private bool _isRunning;
    private bool _isDetailsVisible;
    private string _banner = "";
    private TrafficLight _overallLight;

    public MainViewModel(
        GetDashboard dashboard,
        RunBackup runBackup,
        RunDueTasks runDueTasks,
        MarkNoticeRead markNoticeRead,
        GetTask getTask,
        DeleteTask deleteTask,
        GetRecentExecutions recentExecutions,
        IClock clock)
    {
        _dashboard = dashboard;
        _runBackup = runBackup;
        _runDueTasks = runDueTasks;
        _markNoticeRead = markNoticeRead;
        _getTask = getTask;
        _deleteTask = deleteTask;
        _recentExecutions = recentExecutions;
        _clock = clock;
        _lastTick = clock.Now;
        BackupNowCommand = new AsyncRelayCommand(BackupNowAsync, () => SelectedTask is not null && !IsRunning);
        MarkNoticeReadCommand = new AsyncRelayCommand<Guid>(MarkNoticeReadAsync);
        ToggleDetailsCommand = new AsyncRelayCommand(ToggleDetailsAsync);
    }

    public ObservableCollection<TaskItem> Tasks { get; } = [];
    public ObservableCollection<NoticeItem> Notices { get; } = [];
    public ObservableCollection<string> Details { get; } = [];

    public IAsyncRelayCommand BackupNowCommand { get; }
    public IAsyncRelayCommand<Guid> MarkNoticeReadCommand { get; }
    public IAsyncRelayCommand ToggleDetailsCommand { get; }

    public TaskItem? SelectedTask
    {
        get => _selectedTask;
        set
        {
            if (SetProperty(ref _selectedTask, value)) BackupNowCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value)) BackupNowCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsDetailsVisible
    {
        get => _isDetailsVisible;
        private set => SetProperty(ref _isDetailsVisible, value);
    }

    /// <summary>Latest in-app message; empty when there is nothing to say.</summary>
    public string Banner
    {
        get => _banner;
        set => SetProperty(ref _banner, value);
    }

    public string OverallColorHex => Lights.Color(_overallLight);
    public string TrayIconKey => Lights.TrayIconKey(_overallLight);

    public async Task RefreshAsync()
    {
        var view = await _dashboard.ExecuteAsync(CancellationToken.None);
        var selected = SelectedTask?.Id;

        Tasks.Clear();
        foreach (var task in view.Tasks) Tasks.Add(new TaskItem(task));
        // CE-001: with a single task there is nothing to choose, so one click is enough.
        SelectedTask = Tasks.Count == 1 ? Tasks[0] : Tasks.FirstOrDefault(t => t.Id == selected);

        Notices.Clear();
        foreach (var notice in view.UnreadNotices) Notices.Add(new NoticeItem(notice));

        _overallLight = view.OverallLight;
        OnPropertyChanged(nameof(OverallColorHex));
        OnPropertyChanged(nameof(TrayIconKey));
        if (IsDetailsVisible) await LoadDetailsAsync();
    }

    /// <summary>RF-002: called by the shell timer. A tick that arrives during a run is picked up by the next one.</summary>
    public async Task RunScheduledAsync()
    {
        if (IsRunning) return;
        var (last, now) = (_lastTick, _clock.Now);
        _lastTick = now;
        if (!Tasks.Any(t => Schedule.IsDue(t.ScheduledAt, last, now))) return;
        await RunAsync(() => _runDueTasks.ExecuteAsync(last, now, CancellationToken.None));
    }

    public async Task DeleteSelectedAsync()
    {
        if (SelectedTask is not { } task) return;
        await _deleteTask.ExecuteAsync(task.Id, CancellationToken.None);
        await RefreshAsync();
    }

    public Task<BackupTask?> GetSelectedTaskAsync() => SelectedTask is { } task
        ? _getTask.ExecuteAsync(task.Id, CancellationToken.None)
        : Task.FromResult<BackupTask?>(null);

    private Task BackupNowAsync()
    {
        var id = SelectedTask!.Id;
        return RunAsync(() => _runBackup.ExecuteAsync(id, RunType.Manual, CancellationToken.None));
    }

    private async Task RunAsync(Func<Task> backup)
    {
        IsRunning = true;
        try
        {
            await Task.Run(backup);
        }
        catch (Exception)
        {
            // The shell must survive any adapter failure; RunBackup already records the expected ones.
            Banner = "El respaldo no se pudo hacer. Revisa los discos e inténtalo de nuevo.";
        }
        finally
        {
            IsRunning = false;
        }
        await RefreshAsync();
    }

    private async Task MarkNoticeReadAsync(Guid noticeId)
    {
        await _markNoticeRead.ExecuteAsync(noticeId, CancellationToken.None);
        await RefreshAsync();
    }

    private async Task ToggleDetailsAsync()
    {
        IsDetailsVisible = !IsDetailsVisible;
        if (IsDetailsVisible) await LoadDetailsAsync();
        else Details.Clear();
    }

    private async Task LoadDetailsAsync()
    {
        var recent = await _recentExecutions.ExecuteAsync(20, CancellationToken.None);
        Details.Clear();
        foreach (var run in recent) Details.Add(Describe(run));
    }

    private static string Describe(Execution run)
    {
        var lines = new List<string>
        {
            $"{run.StartedAt:dd/MM/yyyy HH:mm} · {run.TaskName} · {run.ArchiveName ?? "sin archivo"}",
        };
        if (run.SourceSha256 is not null) lines.Add($"SHA-256: {run.SourceSha256}");
        if (run.FailureReason is not null) lines.Add($"Error: {run.FailureReason}");
        lines.AddRange(run.Results.Select(r => r.Succeeded
            ? $"✔ {r.ArchivePath} ({r.Sha256})"
            : $"✘ {r.Destination}: {r.Error}"));
        return string.Join(Environment.NewLine, lines);
    }
}
