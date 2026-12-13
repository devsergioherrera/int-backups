using System.IO.Compression;
using IntBackups.Domain;
using IntBackups.Infrastructure;

namespace IntBackups.Infrastructure.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("intbackups-test-").FullName;
    public string Sub(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);
    public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } }
}

[Trait("Task", "T08")]
public class JsonStoreTests
{
    [Fact]
    public async Task Tasks_roundtrip_across_instances()
    {
        using var tmp = new TempDir();
        var t = new BackupTask(Guid.NewGuid(), "WorldOffice", [@"C:\WO"], [@"D:\c", @"E:\"], new TimeOnly(18, 0));
        await new JsonStore(tmp.Path).SaveAsync(t, default);
        await new JsonStore(tmp.Path).SaveAsync(t with { Name = "WO2" }, default);

        var all = await new JsonStore(tmp.Path).GetAllAsync(default);
        var only = Assert.Single(all);
        Assert.Equal("WO2", only.Name);
        Assert.Equal(t.Destinations, only.Destinations);
        Assert.Equal(t.ScheduledAt, only.ScheduledAt);
        Assert.True(File.Exists(tmp.Sub("tasks.json")));

        await new JsonStore(tmp.Path).DeleteAsync(t.Id, default);
        Assert.Empty(await new JsonStore(tmp.Path).GetAllAsync(default));
    }

    [Fact]
    public async Task Missing_files_mean_empty()
    {
        using var tmp = new TempDir();
        var s = new JsonStore(tmp.Sub("nested", "data"));
        Assert.Empty(await s.GetAllAsync(default));
        Assert.Null(await s.GetLatestAsync(Guid.NewGuid(), default));
        Assert.Empty(await s.GetUnreadAsync(default));
    }

    [Fact]
    public async Task Executions_and_notices_roundtrip()
    {
        using var tmp = new TempDir();
        var taskId = Guid.NewGuid();
        var older = new Execution(Guid.NewGuid(), taskId, "WO", new DateTime(2026, 12, 12, 18, 0, 0), RunType.Programado, RunOutcome.Success, "a.zip", "aa",
            [new DestinationResult(@"D:\c", true, @"D:\c\WO\a.zip", "aa", null)], null);
        var newer = older with { Id = Guid.NewGuid(), StartedAt = older.StartedAt.AddDays(1), Outcome = RunOutcome.CompletedWithWarnings };
        await new JsonStore(tmp.Path).AddAsync(newer, default);
        await new JsonStore(tmp.Path).AddAsync(older, default);

        var s = new JsonStore(tmp.Path);
        Assert.Equal(newer.Id, (await s.GetLatestAsync(taskId, default))!.Id);
        Assert.Equal(new[] { newer.Id, older.Id }, (await s.GetRecentAsync(10, default)).Select(e => e.Id).ToArray());
        Assert.Equal(RunOutcome.CompletedWithWarnings, (await s.GetLatestAsync(taskId, default))!.Outcome);
        Assert.Equal(@"D:\c\WO\a.zip", (await s.GetLatestAsync(taskId, default))!.Results[0].ArchivePath);

        var n = new Notice(Guid.NewGuid(), taskId, newer.Id, newer.StartedAt, TrafficLight.Yellow, "El respaldo \"WO\" no se pudo guardar en: E:\\", false);
        await s.AddAsync(n, default);
        Assert.Equal(n.Message, Assert.Single(await new JsonStore(tmp.Path).GetUnreadAsync(default)).Message);
        await s.MarkReadAsync(n.Id, default);
        Assert.Empty(await new JsonStore(tmp.Path).GetUnreadAsync(default));
    }

    [Fact]
    public async Task No_temp_files_left_after_write()
    {
        using var tmp = new TempDir();
        await new JsonStore(tmp.Path).SaveAsync(new BackupTask(Guid.NewGuid(), "x", ["a"], ["b"], default), default);
        Assert.Equal(new[] { "tasks.json" }, Directory.GetFiles(tmp.Path).Select(System.IO.Path.GetFileName).ToArray());
    }
}

[Trait("Task", "T09")]
public class ZipAndChecksumTests
{
    [Fact]
    public async Task Sha256_matches_known_vector()
    {
        using var tmp = new TempDir();
        var f = tmp.Sub("abc.txt");
        await File.WriteAllTextAsync(f, "abc");
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", await new Sha256Checksum().Sha256Async(f, default));
    }

    [Fact]
    public async Task Zip_contains_every_source_under_its_folder_name()
    {
        using var tmp = new TempDir();
        Directory.CreateDirectory(tmp.Sub("Datos", "sub"));
        Directory.CreateDirectory(tmp.Sub("Empresa2"));
        await File.WriteAllTextAsync(tmp.Sub("Datos", "a.dat"), "uno");
        await File.WriteAllTextAsync(tmp.Sub("Datos", "sub", "b.dat"), "dos");
        await File.WriteAllTextAsync(tmp.Sub("Empresa2", "c.dat"), "tres");
        var work = tmp.Sub("work");
        Directory.CreateDirectory(work);

        var info = await new ZipArchiver(new Sha256Checksum()).CreateAsync([tmp.Sub("Datos"), tmp.Sub("Empresa2")], work, "WO_2026-12-13_manual.zip", default);

        Assert.Equal(System.IO.Path.Combine(work, "WO_2026-12-13_manual.zip"), info.Path);
        Assert.Equal(new FileInfo(info.Path).Length, info.SizeBytes);
        Assert.Equal(await new Sha256Checksum().Sha256Async(info.Path, default), info.Sha256);
        using var zip = ZipFile.OpenRead(info.Path);
        Assert.Equal(new[] { "Datos/a.dat", "Datos/sub/b.dat", "Empresa2/c.dat" }, zip.Entries.Where(e => e.Length > 0 || !e.FullName.EndsWith('/')).Select(e => e.FullName).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        using var r = new StreamReader(zip.GetEntry("Datos/sub/b.dat")!.Open());
        Assert.Equal("dos", await r.ReadToEndAsync());
    }

    [Fact]
    public async Task Missing_source_throws()
    {
        using var tmp = new TempDir();
        await Assert.ThrowsAnyAsync<IOException>(() => new ZipArchiver(new Sha256Checksum()).CreateAsync([tmp.Sub("nope")], tmp.Path, "x.zip", default));
    }
}

[Trait("Task", "T10")]
public class LocalFileSystemTests
{
    [Fact]
    public async Task Copy_creates_identical_file_and_never_overwrites()
    {
        using var tmp = new TempDir();
        var fs = new LocalFileSystem();
        var src = tmp.Sub("a.zip");
        await File.WriteAllTextAsync(src, "contenido");
        var dest = tmp.Sub("dest", "WO", "a.zip");
        fs.CreateDirectory(tmp.Sub("dest", "WO"));

        await fs.CopyAsync(src, dest, default);
        Assert.True(fs.FileExists(dest));
        Assert.Equal("contenido", await File.ReadAllTextAsync(dest));
        Assert.False(File.Exists(dest + ".partial"));

        await File.WriteAllTextAsync(src, "otro");
        await Assert.ThrowsAnyAsync<IOException>(() => fs.CopyAsync(src, dest, default));
        Assert.Equal("contenido", await File.ReadAllTextAsync(dest));
    }

    [Fact]
    public void Availability_and_free_space()
    {
        using var tmp = new TempDir();
        var fs = new LocalFileSystem();
        Assert.True(fs.IsAvailable(tmp.Path));
        Assert.False(fs.IsAvailable(tmp.Sub("no-existe")));
        Assert.True(fs.FreeBytes(tmp.Path) > 0);
    }

    [Fact]
    public void Temp_directories_are_created_and_deleted()
    {
        var fs = new LocalFileSystem();
        var d = fs.CreateTempDirectory();
        File.WriteAllText(System.IO.Path.Combine(d, "x"), "y");
        fs.DeleteDirectory(d);
        Assert.False(Directory.Exists(d));
        Assert.Equal(System.IO.Path.Combine("a", "b", "c"), fs.Combine("a", "b", "c"));
    }
}

[Trait("Task", "T11")]
public class LockDetectorTests
{
    [Fact]
    public async Task Detects_this_process_holding_a_file()
    {
        using var tmp = new TempDir();
        var f = tmp.Sub("db.dat");
        await File.WriteAllTextAsync(f, "x");
        var detector = new RestartManagerLockDetector();

        Assert.Empty(await detector.FindLockingProcessesAsync([tmp.Path], default));
        if (!OperatingSystem.IsWindows()) return;

        using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var found = await detector.FindLockingProcessesAsync([tmp.Path], default);
            Assert.Contains(found, p => p.ProcessId == Environment.ProcessId && !string.IsNullOrWhiteSpace(p.DisplayName));
        }
        Assert.Empty(await detector.FindLockingProcessesAsync([tmp.Path], default));
    }
}

[Trait("Task", "T12")]
public class ClockAndDelayTests
{
    [Fact]
    public void Clock_is_local_now() => Assert.InRange(new SystemClock().Now, DateTime.Now.AddSeconds(-5), DateTime.Now.AddSeconds(5));

    [Fact]
    public async Task Delay_honors_cancellation()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new TaskDelay().WaitAsync(TimeSpan.FromMinutes(5), cts.Token));
    }
}
