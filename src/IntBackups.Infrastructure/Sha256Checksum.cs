using System.Security.Cryptography;
using IntBackups.Application.Ports;

namespace IntBackups.Infrastructure;

/// <summary>T09.</summary>
public sealed class Sha256Checksum : IChecksum
{
    public async Task<string> Sha256Async(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct));
    }
}
