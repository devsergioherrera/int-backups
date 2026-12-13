using System.Text.Json;
using System.Text.Json.Serialization;
using IntBackups.Application.Ports;
using IntBackups.Domain;

namespace IntBackups.Infrastructure;

/// <summary>T08. Persists to {dataDirectory}/tasks.json, executions.json, notices.json (System.Text.Json, UTF-8, indented).
/// Writes are atomic (write temp file, then File.Move overwrite). A missing file means an empty list.</summary>
public sealed class JsonStore(string dataDirectory) : ITaskRepository, IExecutionRepository, INoticeRepository
{
    private const string TasksFile = "tasks.json";
    private const string ExecutionsFile = "executions.json";
    private const string NoticesFile = "notices.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    // The scheduler and the UI share one instance; serialize read-modify-write cycles.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public string DataDirectory { get; } = dataDirectory;

    public Task<IReadOnlyList<BackupTask>> GetAllAsync(CancellationToken ct) =>
        QueryAsync<BackupTask, IReadOnlyList<BackupTask>>(TasksFile, items => items, ct);

    public Task<BackupTask?> GetAsync(Guid id, CancellationToken ct) =>
        QueryAsync<BackupTask, BackupTask?>(TasksFile, items => items.Find(t => t.Id == id), ct);

    public Task SaveAsync(BackupTask task, CancellationToken ct) =>
        UpdateAsync<BackupTask>(TasksFile, items =>
        {
            var index = items.FindIndex(t => t.Id == task.Id);
            if (index < 0) items.Add(task);
            else items[index] = task;
        }, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct) =>
        UpdateAsync<BackupTask>(TasksFile, items => items.RemoveAll(t => t.Id == id), ct);

    public Task AddAsync(Execution execution, CancellationToken ct) =>
        UpdateAsync<Execution>(ExecutionsFile, items => items.Add(execution), ct);

    public Task<Execution?> GetLatestAsync(Guid taskId, CancellationToken ct) =>
        QueryAsync<Execution, Execution?>(ExecutionsFile,
            items => items.Where(e => e.TaskId == taskId).MaxBy(e => e.StartedAt), ct);

    public Task<IReadOnlyList<Execution>> GetRecentAsync(int count, CancellationToken ct) =>
        QueryAsync<Execution, IReadOnlyList<Execution>>(ExecutionsFile,
            items => items.OrderByDescending(e => e.StartedAt).Take(count).ToList(), ct);

    public Task AddAsync(Notice notice, CancellationToken ct) =>
        UpdateAsync<Notice>(NoticesFile, items => items.Add(notice), ct);

    public Task<IReadOnlyList<Notice>> GetUnreadAsync(CancellationToken ct) =>
        QueryAsync<Notice, IReadOnlyList<Notice>>(NoticesFile,
            items => items.Where(n => !n.IsRead).OrderByDescending(n => n.CreatedAt).ToList(), ct);

    public Task MarkReadAsync(Guid noticeId, CancellationToken ct) =>
        UpdateAsync<Notice>(NoticesFile, items =>
        {
            var index = items.FindIndex(n => n.Id == noticeId);
            if (index >= 0) items[index] = items[index] with { IsRead = true };
        }, ct);

    private async Task<TResult> QueryAsync<TItem, TResult>(string file, Func<List<TItem>, TResult> query, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return query(await ReadAsync<TItem>(file, ct));
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task UpdateAsync<TItem>(string file, Action<List<TItem>> change, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var items = await ReadAsync<TItem>(file, ct);
            change(items);
            await WriteAsync(file, items, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<TItem>> ReadAsync<TItem>(string file, CancellationToken ct)
    {
        var path = Path.Combine(DataDirectory, file);
        if (!File.Exists(path)) return [];

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<TItem>>(stream, Options, ct) ?? [];
    }

    private async Task WriteAsync<TItem>(string file, List<TItem> items, CancellationToken ct)
    {
        Directory.CreateDirectory(DataDirectory);
        var path = Path.Combine(DataDirectory, file);
        var temp = path + ".tmp";
        try
        {
            await using (var stream = File.Create(temp))
            {
                await JsonSerializer.SerializeAsync(stream, items, Options, ct);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
