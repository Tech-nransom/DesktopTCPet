using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace DesktopTCPet.Services;

public sealed class TrayService : IDisposable
{
    private readonly MainWindow _petWindow;
    private readonly BreakReminderService _reminders;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Icon _icon;
    private readonly System.Windows.Threading.DispatcherTimer _tooltipTimer;

    public TrayService(MainWindow petWindow, BreakReminderService reminders)
    {
        _petWindow = petWindow;
        _reminders = reminders;
        _icon = CreatePetIcon();

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = L.T("tray_tip"),
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip { ShowImageMargin = false }
        };

        _notifyIcon.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                _petWindow.ToggleVisibility();
            }
        };

        BuildMenu();
        _tooltipTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _tooltipTimer.Tick += (_, _) => UpdateTooltip();
        _tooltipTimer.Start();
    }

    private void BuildMenu()
    {
        Forms.ContextMenuStrip menu = _notifyIcon.ContextMenuStrip!;
        menu.Items.Clear();
        menu.Font = new Font("Segoe UI", 9.5f);

        if (_petWindow.IsMeditating)
        {
            menu.Items.Add(L.T("menu_stop"), null, (_, _) => _petWindow.EndMeditation(completed: false));
        }
        else
        {
            menu.Items.Add(L.T("menu_meditate"), null, (_, _) => _petWindow.StartFreeMeditation(withMusic: true));
            menu.Items.Add(L.T("menu_pause_now"), null, (_, _) => _petWindow.PauseNow());
        }

        menu.Items.Add(L.T("menu_chart"), null, (_, _) => _petWindow.OpenChart());
        menu.Items.Add(L.T("menu_reminders"), null, (_, _) => _petWindow.OpenReminders());
        menu.Items.Add(L.T(_petWindow.IsQuiet ? "tray_quiet_end" : "tray_quiet_1h"), null, (_, _) => _petWindow.ToggleQuietHour());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(L.T("menu_show_hide"), null, (_, _) => _petWindow.ToggleVisibility());
        menu.Items.Add(L.T("menu_exit"), null, (_, _) => System.Windows.Application.Current.Shutdown());
        UpdateTooltip();
    }

    private void UpdateTooltip()
    {
        string text = _reminders.NextPauseIn is TimeSpan next
            ? L.F("tray_tip_next", L.Minutes(Math.Ceiling(next.TotalMinutes)))
            : L.T("tray_tip");
        _notifyIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    private static Icon CreatePetIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/MeditationPetTransparent.png");
            using var stream = System.Windows.Application.GetResourceStream(uri).Stream;
            using var source = new Bitmap(stream);
            int size = Forms.SystemInformation.SmallIconSize.Width * 2;
            using var bitmap = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                double scale = Math.Min(size / (double)source.Width, size / (double)source.Height);
                float w = (float)(source.Width * scale);
                float h = (float)(source.Height * scale);
                g.DrawImage(source, (size - w) / 2, (size - h) / 2, w, h);
            }

            IntPtr handle = bitmap.GetHicon();
            using Icon temp = Icon.FromHandle(handle);
            var icon = (Icon)temp.Clone();
            DestroyIcon(handle);
            return icon;
        }
        catch (Exception)
        {
            return (Icon)SystemIcons.Application.Clone();
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    public void Dispose()
    {
        _tooltipTimer.Stop();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}
