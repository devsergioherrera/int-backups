using System.Globalization;
using IntBackups.Application.UseCases;
using IntBackups.Domain;

namespace IntBackups.Presentation;

public sealed class TaskItem(TaskStatusView view)
{
    public Guid Id { get; } = view.TaskId;
    public string Name { get; } = view.Name;
    public TimeOnly ScheduledAt { get; } = view.ScheduledAt;
    public string ColorHex { get; } = Lights.Color(view.Light);
    public string Summary { get; } =
        $"Todos los días a las {view.ScheduledAt.ToString("HH:mm", CultureInfo.InvariantCulture)} · " +
        (view.LastRunAt is { } at
            ? $"último: {at.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)}"
            : "aún sin respaldos");
}

public sealed class NoticeItem(Notice notice)
{
    public Guid Id { get; } = notice.Id;
    public string Message { get; } = notice.Message;
    public string ColorHex { get; } = Lights.Color(notice.Light);
    public string When { get; } = notice.CreatedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
}
