using IntBackups.Application.Ports;
using IntBackups.Domain;

namespace IntBackups.Presentation;

/// <summary>RF-007: turns use-case notifications into a title and a Spanish message.
/// The shell decides how to show them (in-app banner and toast) and on which thread.</summary>
public sealed class BannerNotifier(Action<string, string> show) : IUserNotifier
{
    public void AskToCloseProgram(string taskName, IReadOnlyList<LockingProcess> processes)
    {
        var programs = string.Join(", ", processes.Select(p => p.DisplayName).Distinct());
        show(taskName, Messages.CloseProgram(programs));
    }

    public void BackupFinished(Execution execution) => show(execution.TaskName, execution.Outcome switch
    {
        RunOutcome.Success => "El respaldo se guardó bien.",
        RunOutcome.CompletedWithWarnings => "El respaldo se guardó, pero falló en algún destino.",
        _ => "El respaldo no se pudo hacer.",
    });
}
