using DesktopTCPet.Services;
using System.Windows;

namespace DesktopTCPet;

public partial class App : System.Windows.Application
{
    private PetStateStore? _stateStore;
    private TrayService? _trayService;
    private BreakReminderService? _breakReminderService;
    private MainWindow? _mainWindow;

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _stateStore = new PetStateStore();
        PetState state = _stateStore.Load();

        _mainWindow = new MainWindow(state, _stateStore);
        _trayService = new TrayService(_mainWindow, state, _stateStore);
        _breakReminderService = new BreakReminderService(_mainWindow, state, _stateStore);

        _mainWindow.Show();
        _breakReminderService.Start();
    }

    private void Application_Exit(object sender, ExitEventArgs e)
    {
        _breakReminderService?.Dispose();
        _trayService?.Dispose();
        _stateStore?.Save();
    }
}
