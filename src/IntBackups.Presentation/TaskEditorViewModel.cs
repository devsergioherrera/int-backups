using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using IntBackups.Application.UseCases;
using IntBackups.Domain;

namespace IntBackups.Presentation;

/// <summary>Create or edit a task (RF-001, RF-009).</summary>
public sealed class TaskEditorViewModel : ObservableObject
{
    private readonly SaveTask _saveTask;
    private readonly Guid _id;
    private string _name;
    private TimeSpan _time;
    private string _warning = "";
    private string _error = "";

    public TaskEditorViewModel(SaveTask saveTask, BackupTask? existing = null)
    {
        _saveTask = saveTask;
        _id = existing?.Id ?? Guid.NewGuid();
        _name = existing?.Name ?? "";
        _time = existing?.ScheduledAt.ToTimeSpan() ?? new TimeSpan(18, 0, 0);
        Sources = new(existing?.Sources ?? []);
        Destinations = new(existing?.Destinations ?? []);
        UpdateWarning();
    }

    public ObservableCollection<string> Sources { get; }
    public ObservableCollection<string> Destinations { get; }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public TimeSpan Time
    {
        get => _time;
        set => SetProperty(ref _time, value);
    }

    /// <summary>RF-009: shown as soon as a destination falls inside a source.</summary>
    public string Warning
    {
        get => _warning;
        private set => SetProperty(ref _warning, value);
    }

    public string Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    public void AddSource(string path) => Change(Sources, list => list.Add(path));
    public void RemoveSource(string path) => Change(Sources, list => list.Remove(path));
    public void AddDestination(string path) => Change(Destinations, list => list.Add(path));
    public void RemoveDestination(string path) => Change(Destinations, list => list.Remove(path));

    /// <summary>True when the task was stored; otherwise <see cref="Error"/> says why.</summary>
    public async Task<bool> SaveAsync()
    {
        var issues = await _saveTask.ExecuteAsync(Draft(), CancellationToken.None);
        Error = string.Join(Environment.NewLine, issues.Select(i => Spanish(i.Code)).Distinct());
        return issues.Count == 0;
    }

    private void Change(ObservableCollection<string> list, Action<ObservableCollection<string>> change)
    {
        change(list);
        UpdateWarning();
    }

    private void UpdateWarning() => Warning = TaskValidation.Validate(Draft())
        .Any(i => i.Code == ValidationCode.DestinationInsideSource)
            ? Spanish(ValidationCode.DestinationInsideSource)
            : "";

    private BackupTask Draft() =>
        new(_id, Name.Trim(), Sources.ToList(), Destinations.ToList(), TimeOnly.FromTimeSpan(Time));

    private static string Spanish(ValidationCode code) => code switch
    {
        ValidationCode.NameRequired => "Escribe un nombre para la tarea.",
        ValidationCode.SourceRequired => "Elige al menos una carpeta para respaldar.",
        ValidationCode.DestinationRequired => "Elige al menos un lugar donde guardar la copia.",
        ValidationCode.DestinationInsideSource => "Un destino está dentro de la carpeta que se respalda. Elige otro lugar.",
        ValidationCode.DuplicateDestination => "Hay un destino repetido.",
        _ => "Revisa los datos de la tarea.",
    };
}
