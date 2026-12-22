namespace IntBackups.Infrastructure;

/// <summary>Turns system errors (English) into messages the user understands; the original stays as InnerException.</summary>
public static class FileErrors
{
    private const int HandleDiskFull = unchecked((int)0x80070027);
    private const int DiskFull = unchecked((int)0x80070070);

    public static IOException Explain(Exception error, string path) => new(
        error switch
        {
            UnauthorizedAccessException => $"no hay permiso para usar {path}",
            IOException { HResult: HandleDiskFull or DiskFull } => $"no hay espacio suficiente en {path}",
            _ => $"no se pudo leer o escribir {path}",
        },
        error);

    public static bool IsFileError(Exception error) => error is IOException or UnauthorizedAccessException;
}
