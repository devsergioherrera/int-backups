using System.IO.Compression;
using System.Security.Cryptography;

namespace IntBackups.Infrastructure.Tests;

[Trait("Task", "T09")]
public sealed class VerificationTests
{
    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    private static string MakeZip(TempDir tmp)
    {
        var path = tmp.Sub("a.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry("Datos/a.dat").Open());
        writer.Write("uno");
        return path;
    }

    [Fact]
    public async Task Accepts_entries_identical_to_the_originals()
    {
        using var tmp = new TempDir();
        await ZipVerifier.VerifyAsync(MakeZip(tmp), new Dictionary<string, string> { ["Datos/a.dat"] = Hash("uno") }, default);
    }

    [Theory]
    [InlineData("Datos/a.dat", "otro")]
    [InlineData("Datos/falta.dat", "uno")]
    public async Task Rejects_a_different_or_missing_entry_in_spanish(string entry, string original)
    {
        using var tmp = new TempDir();
        var error = await Assert.ThrowsAsync<IOException>(() =>
            ZipVerifier.VerifyAsync(MakeZip(tmp), new Dictionary<string, string> { [entry] = Hash(original) }, default));
        Assert.Equal($"la copia no coincide con el original: {entry}", error.Message);
    }

    [Fact]
    public async Task Missing_source_is_explained_in_spanish()
    {
        using var tmp = new TempDir();
        var error = await Assert.ThrowsAnyAsync<IOException>(() =>
            new ZipArchiver(new Sha256Checksum()).CreateAsync([tmp.Sub("nope")], tmp.Path, "x.zip", default));
        Assert.StartsWith("no se encontró la carpeta", error.Message);
    }

    [Fact]
    public void System_errors_are_explained_in_spanish()
    {
        Assert.Equal(@"no hay permiso para usar C:\x", FileErrors.Explain(new UnauthorizedAccessException("Access denied"), @"C:\x").Message);
        Assert.Equal(@"no se pudo leer o escribir C:\x", FileErrors.Explain(new IOException("Sharing violation"), @"C:\x").Message);
        Assert.Equal(@"no hay espacio suficiente en C:\x", FileErrors.Explain(new IOException("Disk full", unchecked((int)0x80070070)), @"C:\x").Message);
    }
}
