namespace IntBackups.Domain;

// FROZEN SIGNATURES. Bodies are implemented by the `core` agent (tasks T01-T03).

/// <summary>RF-004, RF-005, RF-014: archive and folder names.</summary>
public static class ArchiveNaming
{
    /// <summary>"{task}_{yyyy-MM-dd}_{manual|programado}". Characters invalid in Windows file names
    /// (&lt;&gt;:"/\|?*) and control characters become '-'. Leading/trailing spaces and dots are trimmed.</summary>
    public static string BaseName(string taskName, DateOnly date, RunType type) => throw new NotImplementedException();

    /// <summary>sequence 1 → "{base}.zip"; sequence n &gt; 1 → "{base}_{n}.zip". sequence &lt; 1 throws ArgumentOutOfRangeException.</summary>
    public static string FileName(string baseName, int sequence) => throw new NotImplementedException();

    /// <summary>The per-task folder inside every destination: the sanitized task name.</summary>
    public static string FolderName(string taskName) => throw new NotImplementedException();
}

/// <summary>RF-008, RF-011: outcome and traffic light.</summary>
public static class OutcomeRules
{
    /// <summary>All succeeded → Success; some → CompletedWithWarnings; none or empty → Failed.</summary>
    public static RunOutcome Evaluate(IReadOnlyList<DestinationResult> results) => throw new NotImplementedException();

    /// <summary>null → None, Success → Green, CompletedWithWarnings → Yellow, Failed → Red.</summary>
    public static TrafficLight ToLight(RunOutcome? outcome) => throw new NotImplementedException();
}

/// <summary>RF-001, RF-009: task validation. Paths compare case-insensitively, '/' equals '\', trailing separators ignored.</summary>
public static class TaskValidation
{
    /// <summary>Returns every issue found (empty list when valid). A destination equal to or under any source
    /// is DestinationInsideSource. "C:\Datos2" is NOT inside "C:\Datos".</summary>
    public static IReadOnlyList<ValidationIssue> Validate(BackupTask task) => throw new NotImplementedException();

    public static bool IsSameOrInside(string candidate, string parent) => throw new NotImplementedException();
}

/// <summary>RF-002: schedule.</summary>
public static class Schedule
{
    /// <summary>True when the scheduled time-of-day falls in (lastCheck, now], across midnight too.
    /// now &lt;= lastCheck → false.</summary>
    public static bool IsDue(TimeOnly scheduledAt, DateTime lastCheck, DateTime now) => throw new NotImplementedException();

    /// <summary>Next occurrence strictly after now.</summary>
    public static DateTime NextRun(TimeOnly scheduledAt, DateTime now) => throw new NotImplementedException();
}

/// <summary>User-facing Spanish texts (the user is not technical).</summary>
public static class Messages
{
    /// <summary>"Cierra {program} para que se ejecute el respaldo"</summary>
    public static string CloseProgram(string program) => throw new NotImplementedException();

    /// <summary>"El respaldo \"{task}\" no se pudo guardar en: {d1}, {d2}" (destinations in order).</summary>
    public static string DestinationsFailed(string task, IReadOnlyList<string> destinations) => throw new NotImplementedException();

    /// <summary>"El respaldo \"{task}\" falló: {reason}"</summary>
    public static string TaskFailed(string task, string reason) => throw new NotImplementedException();
}
