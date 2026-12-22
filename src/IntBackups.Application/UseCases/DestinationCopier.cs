using IntBackups.Application.Ports;
using IntBackups.Domain;

namespace IntBackups.Application.UseCases;

/// <summary>Copies the archive to one destination and verifies it; a failure never affects the others.</summary>
internal sealed class DestinationCopier(IFileSystem fileSystem, IChecksum checksum)
{
    public async Task<DestinationResult> CopyAsync(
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
}
