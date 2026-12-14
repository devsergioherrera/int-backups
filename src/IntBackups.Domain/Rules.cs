namespace IntBackups.Domain;

// FROZEN SIGNATURES. Bodies are implemented by the `core` agent (tasks T01-T03).

/// <summary>RF-004, RF-005, RF-014: archive and folder names.</summary>
public static class ArchiveNaming
{
    /// <summary>"{task}_{yyyy-MM-dd}_{manual|programado}". Characters invalid in Windows file names
    /// (&lt;&gt;:"/\|?*) and control characters become '-'. Leading/trailing spaces and dots are trimmed.</summary>
    public static string BaseName(string taskName, DateOnly date, RunType type) =>
        $"{Sanitize(taskName)}_{date:yyyy-MM-dd}_{(type == RunType.Manual ? "manual" : "programado")}";

    /// <summary>sequence 1 → "{base}.zip"; sequence n &gt; 1 → "{base}_{n}.zip". sequence &lt; 1 throws ArgumentOutOfRangeException.</summary>
    public static string FileName(string baseName, int sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        return sequence == 1 ? $"{baseName}.zip" : $"{baseName}_{sequence}.zip";
    }

    /// <summary>The per-task folder inside every destination: the sanitized task name.</summary>
    public static string FolderName(string taskName) => Sanitize(taskName);

    private static string Sanitize(string name)
    {
        var chars = name.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '-' : c).ToArray();
        return new string(chars).Trim(' ', '.');
    }
}

/// <summary>RF-008, RF-011: outcome and traffic light.</summary>
public static class OutcomeRules
{
    /// <summary>All succeeded → Success; some → CompletedWithWarnings; none or empty → Failed.</summary>
    public static RunOutcome Evaluate(IReadOnlyList<DestinationResult> results)
    {
        var ok = results.Count(r => r.Succeeded);
        if (ok == 0) return RunOutcome.Failed;
        return ok == results.Count ? RunOutcome.Success : RunOutcome.CompletedWithWarnings;
    }

    /// <summary>null → None, Success → Green, CompletedWithWarnings → Yellow, Failed → Red.</summary>
    public static TrafficLight ToLight(RunOutcome? outcome) => outcome switch
    {
        null => TrafficLight.None,
        RunOutcome.Success => TrafficLight.Green,
        RunOutcome.CompletedWithWarnings => TrafficLight.Yellow,
        _ => TrafficLight.Red,
    };
}

/// <summary>RF-001, RF-009: task validation. Paths compare case-insensitively, '/' equals '\', trailing separators ignored.</summary>
public static class TaskValidation
{
    /// <summary>Returns every issue found (empty list when valid). A destination equal to or under any source
    /// is DestinationInsideSource. "C:\Datos2" is NOT inside "C:\Datos".</summary>
    public static IReadOnlyList<ValidationIssue> Validate(BackupTask task)
    {
        var issues = new List<ValidationIssue>();
        // A name such as "..." sanitizes to nothing and would leave no folder name.
        if (string.IsNullOrWhiteSpace(task.Name) || ArchiveNaming.FolderName(task.Name).Length == 0)
            issues.Add(new(ValidationCode.NameRequired, "Escribe un nombre para la tarea."));
        var sources = task.Sources.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        var destinations = task.Destinations.Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
        if (sources.Count == 0)
            issues.Add(new(ValidationCode.SourceRequired, "Elige al menos una carpeta para respaldar."));
        if (destinations.Count == 0)
            issues.Add(new(ValidationCode.DestinationRequired, "Elige al menos un destino para las copias."));

        foreach (var dest in destinations)
            foreach (var src in sources.Where(src => IsSameOrInside(dest, src)))
                issues.Add(new(ValidationCode.DestinationInsideSource,
                    $"El destino \"{dest}\" está dentro de la carpeta que se respalda (\"{src}\"). Elige otro destino."));

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dest in destinations.Where(d => !seen.Add(Normalize(d))))
            issues.Add(new(ValidationCode.DuplicateDestination, $"El destino \"{dest}\" está repetido."));

        return issues;
    }

    public static bool IsSameOrInside(string candidate, string parent)
    {
        var c = Normalize(candidate);
        var p = Normalize(parent);
        return c.Equals(p, StringComparison.OrdinalIgnoreCase)
            || c.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string path) => path.Trim().Replace('/', '\\').TrimEnd('\\');
}

/// <summary>RF-002: schedule.</summary>
public static class Schedule
{
    /// <summary>True when the scheduled time-of-day falls in (lastCheck, now], across midnight too.
    /// now &lt;= lastCheck → false.</summary>
    public static bool IsDue(TimeOnly scheduledAt, DateTime lastCheck, DateTime now)
    {
        if (now <= lastCheck) return false;
        var latest = now.Date + scheduledAt.ToTimeSpan();
        if (latest > now) latest = latest.AddDays(-1);
        return latest > lastCheck;
    }

    /// <summary>Next occurrence strictly after now.</summary>
    public static DateTime NextRun(TimeOnly scheduledAt, DateTime now)
    {
        var next = now.Date + scheduledAt.ToTimeSpan();
        return next > now ? next : next.AddDays(1);
    }
}

/// <summary>User-facing Spanish texts (the user is not technical).</summary>
public static class Messages
{
    /// <summary>"Cierra {program} para que se ejecute el respaldo"</summary>
    public static string CloseProgram(string program) => $"Cierra {program} para que se ejecute el respaldo";

    /// <summary>"El respaldo \"{task}\" no se pudo guardar en: {d1}, {d2}" (destinations in order).</summary>
    public static string DestinationsFailed(string task, IReadOnlyList<string> destinations) =>
        $"El respaldo \"{task}\" no se pudo guardar en: {string.Join(", ", destinations)}";

    /// <summary>"El respaldo \"{task}\" falló: {reason}"</summary>
    public static string TaskFailed(string task, string reason) => $"El respaldo \"{task}\" falló: {reason}";
}
