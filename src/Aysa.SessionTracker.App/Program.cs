using Avalonia;

namespace Aysa.SessionTracker.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Core.Diagnostics.Log.Error("Unhandled exception (app will close)", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Core.Diagnostics.Log.Error("Unobserved task exception", e.Exception); e.SetObserved(); };
        using var single = SingleInstance.TryAcquire();
        if (single is null) return; // another copy is running
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}

internal static class SingleInstance
{
    public static IDisposable? TryAcquire()
    {
        try
        {
            var m = new Mutex(true, @"Local\AysaSessionTracker.SingleInstance", out var created);
            if (created) return m;
            m.Dispose();
            return null;
        }
        catch
        {
            return new Mutex(); // never block start-up on mutex errors
        }
    }
}
