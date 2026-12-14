using IntBackups.Application.Ports;

namespace IntBackups.Infrastructure;

/// <summary>T12.</summary>
public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}
