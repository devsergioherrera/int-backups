using IntBackups.Application.Ports;

namespace IntBackups.Infrastructure;

/// <summary>T12.</summary>
public sealed class TaskDelay : IDelay
{
    public Task WaitAsync(TimeSpan duration, CancellationToken ct) => Task.Delay(duration, ct);
}
