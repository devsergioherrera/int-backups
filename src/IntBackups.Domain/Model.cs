namespace IntBackups.Domain;

// FROZEN CONTRACT: agents may not change these types without the orchestrator's approval.

public enum RunType { Manual, Programado }

public enum RunOutcome { Success, CompletedWithWarnings, Failed }

public enum TrafficLight { None, Green, Yellow, Red }

public sealed record BackupTask(
    Guid Id,
    string Name,
    IReadOnlyList<string> Sources,
    IReadOnlyList<string> Destinations,
    TimeOnly ScheduledAt);

public sealed record DestinationResult(
    string Destination,
    bool Succeeded,
    string? ArchivePath,
    string? Sha256,
    string? Error);

public sealed record Execution(
    Guid Id,
    Guid TaskId,
    string TaskName,
    DateTime StartedAt,
    RunType Type,
    RunOutcome Outcome,
    string? ArchiveName,
    string? SourceSha256,
    IReadOnlyList<DestinationResult> Results,
    string? FailureReason);

public sealed record Notice(
    Guid Id,
    Guid TaskId,
    Guid ExecutionId,
    DateTime CreatedAt,
    TrafficLight Light,
    string Message,
    bool IsRead);

public enum ValidationCode
{
    NameRequired,
    SourceRequired,
    DestinationRequired,
    DestinationInsideSource,
    DuplicateDestination,
}

public sealed record ValidationIssue(ValidationCode Code, string Message);
