using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace DesktopTCPet.Services;

public sealed class TrayService : IDisposable
{
    private readonly MainWindow _petWindow;
    private readonly PetState _state;
    private readonly PetStateStore _stateStore;
    private readonly Forms.NotifyIcon _notifyIcon;

    public TrayService(MainWindow petWindow, PetState state, PetStateStore stateStore)
    {
        _petWindow = petWindow;
        _state = state;
        _stateStore = stateStore;

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = SystemIcons.Information,
            Text = "Desktop TCPet",
            Visible = true,
            ContextMenuStrip = BuildMenu()
        };

        _notifyIcon.DoubleClick += (_, _) => _petWindow.ToggleVisibility();
    }

    private Forms.ContextMenuStrip BuildMenu()
    {
        var menu = new Forms.ContextMenuStrip();

        menu.Items.Add("Show / Hide", null, (_, _) => _petWindow.ToggleVisibility());
        menu.Items.Add("Right-click pet for options", null, (_, _) => _petWindow.Say("Right-click me for breaks, music, and meditation."));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => System.Windows.Application.Current.Shutdown());

        return menu;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
