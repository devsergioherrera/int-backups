using IntBackups.Application.Ports;

namespace IntBackups.Infrastructure;

/// <summary>T10. Real file system. CopyAsync writes to "{dest}.partial" then renames, and never overwrites an existing file
/// (throws IOException). FreeBytes uses DriveInfo; returns null for UNC paths or on error.</summary>
public sealed class LocalFileSystem : IFileSystem
{
    public bool IsAvailable(string destinationRoot) => Directory.Exists(destinationRoot);

    public bool FileExists(string path) => File.Exists(path);

    public long? FreeBytes(string destinationRoot)
    {
        try
        {
            var full = Path.GetFullPath(destinationRoot);
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return null;
            return new DriveInfo(full).AvailableFreeSpace;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public void CreateDirectory(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception e) when (FileErrors.IsFileError(e))
        {
            throw FileErrors.Explain(e, path);
        }
    }

    public async Task CopyAsync(string sourceFile, string destinationFile, CancellationToken ct)
    {
        if (File.Exists(destinationFile)) throw new IOException($"ya existe el archivo {destinationFile}");

        await using var input = File.OpenRead(sourceFile);
        var partial = destinationFile + ".partial";
        try
        {
            // FileMode.Create replaces a leftover .partial from an interrupted run.
            await using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await input.CopyToAsync(output, ct);
                output.Flush(flushToDisk: true);
            }

            File.Move(partial, destinationFile, overwrite: false);
        }
        catch (Exception e)
        {
            TryDelete(partial);
            if (FileErrors.IsFileError(e)) throw FileErrors.Explain(e, destinationFile);
            throw;
        }
    }

    public string Combine(params string[] parts) => Path.Combine(parts);

    public string CreateTempDirectory() => Directory.CreateTempSubdirectory("intbackups-").FullName;

    public void DeleteDirectory(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
    }

    // Cleanup must not hide the copy error (e.g. the disk was unplugged).
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
