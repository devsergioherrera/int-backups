using IntBackups.Presentation;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace IntBackups.Desktop;

public sealed partial class TaskEditorDialog : ContentDialog
{
    private readonly WindowId _owner;

    public TaskEditorDialog(TaskEditorViewModel viewModel, WindowId owner)
    {
        Vm = viewModel;
        _owner = owner;
        InitializeComponent();
    }

    public TaskEditorViewModel Vm { get; }

    private async void Save_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            args.Cancel = !await Vm.SaveAsync();
        }
        finally
        {
            deferral.Complete();
        }
    }

    private async void AddSource_Click(object sender, RoutedEventArgs e)
    {
        if (await PickFolderAsync() is { } path) Vm.AddSource(path);
    }

    private async void AddDestination_Click(object sender, RoutedEventArgs e)
    {
        if (await PickFolderAsync() is { } path) Vm.AddDestination(path);
    }

    private void RemoveSource_Click(object sender, RoutedEventArgs e)
    {
        if (SourceList.SelectedItem is string path) Vm.RemoveSource(path);
    }

    private void RemoveDestination_Click(object sender, RoutedEventArgs e)
    {
        if (DestinationList.SelectedItem is string path) Vm.RemoveDestination(path);
    }

    private async Task<string?> PickFolderAsync() =>
        (await new FolderPicker(_owner).PickSingleFolderAsync())?.Path;
}
