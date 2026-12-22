using System.IO.Compression;
using System.Security.Cryptography;
using IntBackups.Application.Ports;

namespace IntBackups.Infrastructure;

/// <summary>T09. System.IO.Compression, CompressionLevel.Optimal. Each source folder becomes a top-level
/// directory named after the folder; relative paths use '/'.</summary>
public sealed class ZipArchiver(IChecksum checksum) : IArchiver
{
    public async Task<ArchiveInfo> CreateAsync(IReadOnlyList<string> sources, string workingDirectory, string fileName, CancellationToken ct)
    {
        foreach (var source in sources)
        {
            if (!Directory.Exists(source)) throw new DirectoryNotFoundException($"no se encontró la carpeta {source}");
        }

        var path = Path.Combine(workingDirectory, fileName);
        var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        var originals = new Dictionary<string, string>();
        try
        {
            await using (stream)
            {
                using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var source in sources)
                {
                    try
                    {
                        await AddFolderAsync(zip, source, UniqueName(source, usedNames), originals, ct);
                    }
                    catch (Exception e) when (FileErrors.IsFileError(e))
                    {
                        throw FileErrors.Explain(e, source);
                    }
                }
            }

            await ZipVerifier.VerifyAsync(path, originals, ct);
        }
        catch
        {
            File.Delete(path);
            throw;
        }

        var sha256 = await checksum.Sha256Async(path, ct);
        return new ArchiveInfo(path, sha256, new FileInfo(path).Length);
    }

    private static async Task AddFolderAsync(
        ZipArchive zip, string source, string root, Dictionary<string, string> originals, CancellationToken ct)
    {
        // AttributesToSkip = 0: the default silently leaves hidden and system files out of the backup.
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };

        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos("*", options))
        {
            ct.ThrowIfCancellationRequested();
            var name = root + "/" + Path.GetRelativePath(source, entry.FullName).Replace('\\', '/');

            if (entry is DirectoryInfo directory)
            {
                if (!directory.EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }).Any())
                    zip.CreateEntry(name + "/");
                continue;
            }

            var zipEntry = zip.CreateEntry(name, CompressionLevel.Optimal);
            // The zip format only stores dates from 1980 to 2107.
            if (entry.LastWriteTime.Year is >= 1980 and <= 2107) zipEntry.LastWriteTime = entry.LastWriteTime;

            await using var input = new FileStream(entry.FullName, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var output = zipEntry.Open();
            originals[name] = await CopyAndHashAsync(input, output, ct);
        }
    }

    /// <summary>Hashes exactly the bytes that go into the zip, so a later change to the original is not a false alarm.</summary>
    private static async Task<string> CopyAndHashAsync(Stream input, Stream output, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>Two sources may share a folder name (C:\a\Datos, D:\Datos); suffix them so entries never collide.</summary>
    private static string UniqueName(string source, HashSet<string> used)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        var name = Path.GetFileName(full);
        if (name.Length == 0) name = full.Trim('\\', '/', ':'); // drive root such as E:\
        if (name.Length == 0) name = "root";

        var candidate = name;
        for (var i = 2; !used.Add(candidate); i++) candidate = $"{name}_{i}";
        return candidate;
    }
}
