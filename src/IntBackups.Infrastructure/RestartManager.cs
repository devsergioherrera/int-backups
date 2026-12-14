using System.Runtime.InteropServices;

namespace IntBackups.Infrastructure;

/// <summary>P/Invoke surface of rstrtmgr.dll used by <see cref="RestartManagerLockDetector"/>.</summary>
internal static unsafe partial class RestartManager
{
    public const int SessionKeyLength = 32; // CCH_RM_SESSION_KEY
    public const int ErrorMoreData = 234;

    private const string Library = "rstrtmgr.dll";

    /// <summary>RM_PROCESS_INFO, flattened so it is blittable.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ProcessInfo
    {
        public int ProcessId;
        public uint StartTimeLow;
        public uint StartTimeHigh;
        public fixed char AppName[256];
        public fixed char ServiceShortName[64];
        public int ApplicationType;
        public uint AppStatus;
        public uint TerminalServicesSessionId;
        public int Restartable;
    }

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int RmStartSession(out uint session, int flags, char* sessionKey);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int RmRegisterResources(uint session, uint fileCount, string[] fileNames,
        uint applicationCount, nint applications, uint serviceCount, nint serviceNames);

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int RmGetList(uint session, out uint needed, ref uint count, ProcessInfo* processes, out uint rebootReasons);

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static partial int RmEndSession(uint session);
}
