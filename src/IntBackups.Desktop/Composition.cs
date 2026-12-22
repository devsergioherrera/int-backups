using IntBackups.Application.Ports;
using IntBackups.Application.UseCases;
using IntBackups.Infrastructure;
using IntBackups.Presentation;

namespace IntBackups.Desktop;

/// <summary>Composition root: the only place that picks the adapters.</summary>
internal sealed class Composition
{
    private readonly JsonStore _store;
    private readonly SystemClock _clock = new();

    public Composition(string dataDirectory, IUserNotifier notifier)
    {
        Directory.CreateDirectory(dataDirectory);
        _store = new JsonStore(dataDirectory);
        var fileSystem = new LocalFileSystem();
        var checksum = new Sha256Checksum();
        RunBackup = new RunBackup(
            _store, _store, _store, new ZipArchiver(checksum), fileSystem, checksum,
            new RestartManagerLockDetector(), notifier, _clock, new TaskDelay(), LockRetryPolicy.Default);
        SaveTask = new SaveTask(_store);
    }

    public RunBackup RunBackup { get; }
    public SaveTask SaveTask { get; }

    public MainViewModel CreateMainViewModel() => new(
        new GetDashboard(_store, _store, _store), RunBackup, new RunDueTasks(_store, RunBackup),
        new MarkNoticeRead(_store), new GetTask(_store), new DeleteTask(_store),
        new GetRecentExecutions(_store), _clock);
}
