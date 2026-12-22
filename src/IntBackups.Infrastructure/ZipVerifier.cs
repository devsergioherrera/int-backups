using System.IO.Compression;
using System.Security.Cryptography;

namespace IntBackups.Infrastructure;

/// <summary>RF-006: every file inside the zip must match the bytes read from its original.</summary>
public static class ZipVerifier
{
    /// <param name="originals">Entry name → lowercase hex SHA-256 of the original file.</param>
    public static async Task VerifyAsync(string zipPath, IReadOnlyDictionary<string, string> originals, CancellationToken ct)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var (name, expected) in originals)
        {
            var entry = zip.GetEntry(name) ?? throw Mismatch(name);
            await using var content = entry.Open();
            if (Convert.ToHexStringLower(await SHA256.HashDataAsync(content, ct)) != expected) throw Mismatch(name);
        }
    }

    private static IOException Mismatch(string name) => new($"la copia no coincide con el original: {name}");
}
