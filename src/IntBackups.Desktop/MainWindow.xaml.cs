using IntBackups.Application.UseCases;
using IntBackups.Domain;
using IntBackups.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace IntBackups.Desktop;

public sealed partial class MainWindow : Window
{
    private readonly SaveTask _saveTask;

    public MainWindow(MainViewModel viewModel, SaveTask saveTask)
    {
        Vm = viewModel;
        _saveTask = saveTask;
        InitializeComponent();
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1100, 800));
    }

    public MainViewModel Vm { get; }

    private async void NewTask_Click(object sender, RoutedEventArgs e) => await EditAsync(null);

    private async void EditTask_Click(object sender, RoutedEventArgs e)
    {
        if (await Vm.GetSelectedTaskAsync() is { } task) await EditAsync(task);
    }

    private async void DeleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (Vm.SelectedTask is not { } task) return;
        var confirm = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = $"¿Borrar la tarea \"{task.Name}\"?",
            Content = "Los respaldos ya guardados no se borran.",
            PrimaryButtonText = "Borrar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await confirm.ShowAsync() == ContentDialogResult.Primary) await Vm.DeleteSelectedAsync();
    }

    private async void MarkRead_Click(object sender, RoutedEventArgs e) =>
        await Vm.MarkNoticeReadCommand.ExecuteAsync((Guid)((Button)sender).Tag);

    private async Task EditAsync(BackupTask? task)
    {
        var dialog = new TaskEditorDialog(new TaskEditorViewModel(_saveTask, task), AppWindow.Id)
        {
            XamlRoot = Root.XamlRoot,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) await Vm.RefreshAsync();
    }
}
