using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace IntBackups.Desktop;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--smoke-test", ..])
            return SmokeTest.RunAsync(args[1..]).GetAwaiter().GetResult();

        WinRT.ComWrappersSupport.InitializeComWrappers();

        var instance = AppInstance.FindOrRegisterForKey("IntBackups");
        if (!instance.IsCurrent)
        {
            // Redirecting must not block the STA thread, so it runs on the pool.
            var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => instance.RedirectActivationToAsync(activation).AsTask()).Wait();
            return 0;
        }

        App? app = null;
        instance.Activated += (_, _) => app?.ShowFromAnyThread();
        Microsoft.UI.Xaml.Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            app = new App(startMinimized: args.Contains("--minimized"));
        });
        return 0;
    }
}
