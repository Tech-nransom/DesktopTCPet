using DesktopTCPet.Services;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace DesktopTCPet;

public partial class App : System.Windows.Application
{
    private const string InstanceName = "DesktopTCPet.Instance";
    private const string ShowSignalName = "DesktopTCPet.Show";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showSignal;
    private RegisteredWaitHandle? _showWait;
    private PetStateStore? _stateStore;
    private TrayService? _trayService;
    private BreakReminderService? _breakReminderService;
    private MainWindow? _mainWindow;

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // One pet only: a second launch just brings the existing pet forward.
        _instanceMutex = new Mutex(true, InstanceName, out bool isFirst);
        if (!isFirst)
        {
            try
            {
                EventWaitHandle.OpenExisting(ShowSignalName).Set();
            }
            catch (Exception)
            {
            }

            Shutdown();
            return;
        }

        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        _showWait = ThreadPool.RegisterWaitForSingleObject(
            _showSignal,
            (_, _) => Dispatcher.BeginInvoke(() => _mainWindow?.ShowPet()),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        Task.Run(DefaultMusicService.Warm);

        _stateStore = new PetStateStore();
        PetState state = _stateStore.Load();
        L.Lang = state.Language == "hi" ? "hi" : "en";
        SoundFx.Enabled = state.SoundEffects;
        Task.Run(SoundFx.Warm);
        var chart = new ChartStore();

        _mainWindow = new MainWindow(state, _stateStore, chart);
        _breakReminderService = new BreakReminderService(_mainWindow, state, _stateStore);
        _mainWindow.AttachReminders(_breakReminderService);
        _trayService = new TrayService(_mainWindow, _breakReminderService);

        _mainWindow.Show();
        _breakReminderService.Start();
    }

    private void Application_Exit(object sender, ExitEventArgs e)
    {
        _breakReminderService?.Dispose();
        _trayService?.Dispose();
        _stateStore?.Save();
        _showWait?.Unregister(null);
        _showSignal?.Dispose();
        _instanceMutex?.Dispose();
    }

    private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Keep the pet alive; write the problem down for later.
        try
        {
            Directory.CreateDirectory(PetStateStore.AppFolder);
            File.AppendAllText(
                Path.Combine(PetStateStore.AppFolder, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception)
        {
        }

        e.Handled = true;
    }
}
