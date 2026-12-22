using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using IntBackups.Presentation;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace IntBackups.Desktop;

/// <summary>Window lifetime, tray icon, notifications and the scheduler timer.</summary>
public partial class App : Microsoft.UI.Xaml.Application
{
    private readonly bool _startMinimized;
    private readonly DispatcherQueue _ui = DispatcherQueue.GetForCurrentThread();
    private MainWindow? _window;
    private MainViewModel? _main;
    private TaskbarIcon? _tray;
    private DispatcherQueueTimer? _scheduler;
    private bool _notificationsReady;
    private bool _quitting;

    public App(bool startMinimized)
    {
        _startMinimized = startMinimized;
        InitializeComponent();
        // The scheduler must survive any failure; say what happened instead of closing.
        UnhandledException += (_, e) =>
        {
            e.Handled = true;
            if (_main is not null) _main.Banner = "Algo falló. Cierra la app desde el reloj y vuelve a abrirla.";
        };
    }

    public void ShowFromAnyThread() => _ui.TryEnqueue(ShowWindow);

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IntBackups");
        var services = new Composition(data, new BannerNotifier((title, message) => _ui.TryEnqueue(() => Notify(title, message))));
        _main = services.CreateMainViewModel();
        _window = new MainWindow(_main, services.SaveTask);
        _window.AppWindow.SetIcon(Asset("app.ico"));
        _window.AppWindow.Closing += (_, e) =>
        {
            if (_quitting) return;
            e.Cancel = true;
            _window.AppWindow.Hide();
        };

        RegisterNotifications();
        CreateTray();

        _scheduler = _ui.CreateTimer();
        _scheduler.Interval = TimeSpan.FromSeconds(30);
        _scheduler.Tick += async (_, _) => await _main.RunScheduledAsync();

        if (!_startMinimized) ShowWindow();
        await _main.RefreshAsync();
        _scheduler.Start();
    }

    private static string Asset(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name);

    private void CreateTray()
    {
        var menu = new MenuFlyout();
        // Popup-menu mode only runs commands, not Click handlers.
        menu.Items.Add(new MenuFlyoutItem { Text = "Abrir", Command = new RelayCommand(ShowWindow) });
        menu.Items.Add(new MenuFlyoutItem { Text = "Salir", Command = new RelayCommand(Quit) });

        _tray = new TaskbarIcon
        {
            ToolTipText = "Respaldos",
            ContextFlyout = menu,
            LeftClickCommand = new RelayCommand(ShowWindow),
            NoLeftClickDelay = true,
            Icon = new System.Drawing.Icon(Asset($"{_main!.TrayIconKey}.ico")),
        };
        // Efficiency mode would throttle the scheduler while the window is hidden.
        _tray.ForceCreate(enablesEfficiencyMode: false);

        _main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.TrayIconKey))
                _tray.Icon = new System.Drawing.Icon(Asset($"{_main.TrayIconKey}.ico"));
        };
    }

    private void RegisterNotifications()
    {
        // Toasts are unavailable when elevated or on some editions; the in-app banner always works.
        try
        {
            if (!AppNotificationManager.IsSupported()) return;
            var manager = AppNotificationManager.Default;
            manager.NotificationInvoked += (_, _) => ShowFromAnyThread();
            manager.Register("Respaldos", new Uri(Asset("app.ico")));
            _notificationsReady = true;
        }
        catch (COMException)
        {
            _notificationsReady = false;
        }
    }

    private void Notify(string title, string message)
    {
        // Cleared first so that repeating a message reopens a banner the user closed.
        _main!.Banner = "";
        _main.Banner = message;
        if (!_notificationsReady) return;
        try
        {
            AppNotificationManager.Default.Show(
                new AppNotificationBuilder().AddText(title).AddText(message).BuildNotification());
        }
        catch (COMException)
        {
            _notificationsReady = false;
        }
    }

    private void ShowWindow()
    {
        if (_window is null) return;
        _window.AppWindow.Show();
        // Maximized fits any screen and scaling, and keeps the big controls fully visible.
        (_window.AppWindow.Presenter as OverlappedPresenter)?.Maximize();
        _window.Activate();
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
    }

    private void Quit()
    {
        _quitting = true;
        _scheduler?.Stop();
        _tray?.Dispose();
        if (_notificationsReady) AppNotificationManager.Default.Unregister();
        _window?.Close();
        Exit();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);
}
