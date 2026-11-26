using DesktopTCPet.Services;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace DesktopTCPet;

public partial class CustomReminderWindow : Window
{
    // Suggestions only; the user picks which to add and can edit each afterwards.
    private static readonly (TimeSpan Time, bool Checked)[] TrafficControlSuggestions =
    [
        (new TimeSpan(7, 0, 0), false),
        (new TimeSpan(10, 0, 0), true),
        (new TimeSpan(12, 0, 0), true),
        (new TimeSpan(15, 0, 0), true),
        (new TimeSpan(18, 0, 0), true),
        (new TimeSpan(21, 0, 0), true),
    ];

    private readonly PetState _state;
    private readonly PetStateStore _stateStore;
    private readonly ToggleButton[] _dayChips;
    private readonly DispatcherTimer _undoTimer = new() { Interval = TimeSpan.FromSeconds(7) };
    private CustomReminder? _editing;
    private string? _customMusicPath;
    private bool _loadingForm;
    private CustomReminder? _lastDeleted;

    public CustomReminderWindow(PetState state, PetStateStore stateStore)
    {
        _state = state;
        _stateStore = stateStore;
        InitializeComponent();

        _dayChips = [MonChip, TueChip, WedChip, ThuChip, FriChip, SatChip, SunChip];
        UndoButton.Content = L.IsHindi ? "वापस लाएँ" : "Undo";
        _undoTimer.Tick += (_, _) => HideUndo();

        BuildTrafficControlChips();
        ResetForm();
        Refresh();

        Loaded += (_, _) => AnimateIn();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    /// <summary>True if anything was added, edited or removed.</summary>
    public bool Changed { get; private set; }

    private void AnimateIn()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Shell.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        ShellScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        ShellScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
    }

    #region List

    private void Refresh()
    {
        List<ReminderRow> rows = _state.CustomReminders
            .OrderBy(r => r.TryGetTime(out TimeSpan t) ? t : TimeSpan.MaxValue)
            .Select(r => new ReminderRow(r, _editing == r, OnRowToggled))
            .ToList();
        ReminderList.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRowToggled(CustomReminder reminder)
    {
        if (reminder.Enabled)
        {
            reminder.SkipTodayIfPassed();
        }

        _stateStore.Save();
        Changed = true;
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ReminderRow row)
        {
            LoadForm(row.Reminder);
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ReminderRow row)
        {
            return;
        }

        _state.CustomReminders.Remove(row.Reminder);
        _stateStore.Save();
        Changed = true;

        if (_editing == row.Reminder)
        {
            ResetForm();
        }

        _lastDeleted = row.Reminder;
        UndoText.Text = $"{row.TimeText} · {row.KindText}";
        UndoBar.Visibility = Visibility.Visible;
        _undoTimer.Stop();
        _undoTimer.Start();
        Refresh();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_lastDeleted is not null)
        {
            _state.CustomReminders.Add(_lastDeleted);
            _stateStore.Save();
            Refresh();
        }

        HideUndo();
    }

    private void HideUndo()
    {
        _undoTimer.Stop();
        _lastDeleted = null;
        UndoBar.Visibility = Visibility.Collapsed;
    }

    #endregion

    #region Presets

    private void BuildTrafficControlChips()
    {
        foreach ((TimeSpan time, bool isChecked) in TrafficControlSuggestions)
        {
            TcChips.Children.Add(new ToggleButton
            {
                Style = (Style)FindResource("Chip"),
                Content = FormatTime(time),
                Tag = time,
                IsChecked = isChecked
            });
        }
    }

    private void AddTrafficControl_Click(object sender, RoutedEventArgs e) =>
        TcPresetPanel.Visibility = TcPresetPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private void CancelTcPresets_Click(object sender, RoutedEventArgs e) => TcPresetPanel.Visibility = Visibility.Collapsed;

    private void AddTcPresets_Click(object sender, RoutedEventArgs e)
    {
        foreach (ToggleButton chip in TcChips.Children.OfType<ToggleButton>().Where(c => c.IsChecked == true))
        {
            var time = (TimeSpan)chip.Tag;
            string timeText = time.ToString(@"hh\:mm");
            bool exists = _state.CustomReminders.Any(r => r.Kind == ReminderKind.TrafficControl && r.TimeOfDay == timeText);
            if (exists)
            {
                continue;
            }

            var reminder = new CustomReminder
            {
                Kind = ReminderKind.TrafficControl,
                TimeOfDay = timeText,
                DayMask = 127,
                DurationMinutes = 1,
                ShowPrompt = true,
                StartMeditation = true,
                PlayMusic = false,
                Prompt = ""
            };
            reminder.SkipTodayIfPassed();
            _state.CustomReminders.Add(reminder);
        }

        _stateStore.Save();
        Changed = true;
        TcPresetPanel.Visibility = Visibility.Collapsed;
        Refresh();
    }

    private void AddAmritVela_Click(object sender, RoutedEventArgs e)
    {
        ResetForm();
        KindAv.IsChecked = true;
        HourBox.Focus();
    }

    private void AddCheckIn_Click(object sender, RoutedEventArgs e)
    {
        ResetForm();
        KindCheckIn.IsChecked = true;
        HourBox.Focus();
    }

    #endregion

    #region Form

    private ReminderKind SelectedKind =>
        KindTc.IsChecked == true ? ReminderKind.TrafficControl :
        KindAv.IsChecked == true ? ReminderKind.AmritVela :
        KindCheckIn.IsChecked == true ? ReminderKind.CheckIn :
        ReminderKind.Custom;

    private void ResetForm()
    {
        _loadingForm = true;
        _editing = null;
        FormTitle.Text = L.T("rem_new");
        CancelEditButton.Visibility = Visibility.Collapsed;
        KindCustom.IsChecked = true;
        SetTime(new TimeSpan(9, 0, 0));
        SetDays(127);
        LengthBox.Text = _state.MeditationMinutes.ToString(CultureInfo.InvariantCulture);
        PromptBox.Text = MainWindow.DefaultPrompt(ReminderKind.Custom);
        ShowMessageToggle.IsChecked = true;
        LightToggle.IsChecked = true;
        MusicToggle.IsChecked = false;
        DefaultMusicRadio.IsChecked = true;
        _customMusicPath = null;
        MusicPathText.Text = "";
        ShowError(null);
        _loadingForm = false;
        UpdateFormForKind();
        Refresh();
    }

    private void LoadForm(CustomReminder reminder)
    {
        _loadingForm = true;
        _editing = reminder;
        FormTitle.Text = L.T("rem_edit");
        CancelEditButton.Visibility = Visibility.Visible;

        (reminder.Kind switch
        {
            ReminderKind.TrafficControl => KindTc,
            ReminderKind.AmritVela => KindAv,
            ReminderKind.CheckIn => KindCheckIn,
            _ => KindCustom
        }).IsChecked = true;

        if (reminder.TryGetTime(out TimeSpan time))
        {
            SetTime(time);
        }

        SetDays(reminder.DayMask);
        LengthBox.Text = reminder.DurationMinutes.ToString(CultureInfo.InvariantCulture);
        PromptBox.Text = string.IsNullOrWhiteSpace(reminder.Prompt) ? MainWindow.DefaultPrompt(reminder.Kind) : reminder.Prompt;
        ShowMessageToggle.IsChecked = reminder.ShowPrompt;
        LightToggle.IsChecked = reminder.StartMeditation;
        MusicToggle.IsChecked = reminder.PlayMusic;
        _customMusicPath = reminder.CustomMusicPath;
        (reminder.UseDefaultMusic ? DefaultMusicRadio : CustomMusicRadio).IsChecked = true;
        MusicPathText.Text = _customMusicPath is null ? "" : Path.GetFileName(_customMusicPath);
        ShowError(null);
        _loadingForm = false;
        UpdateFormForKind();
        Refresh();
    }

    private void Kind_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized || _dayChips is null)
        {
            return;
        }

        if (!_loadingForm)
        {
            ApplyKindDefaults(SelectedKind);
        }

        UpdateFormForKind();
    }

    private void ApplyKindDefaults(ReminderKind kind)
    {
        string current = PromptBox.Text.Trim();
        bool isDefaultText = current.Length == 0 || IsDefaultPrompt(current);
        if (isDefaultText)
        {
            PromptBox.Text = MainWindow.DefaultPrompt(kind);
        }

        switch (kind)
        {
            case ReminderKind.TrafficControl:
                LengthBox.Text = "1";
                LightToggle.IsChecked = true;
                MusicToggle.IsChecked = false;
                break;
            case ReminderKind.AmritVela:
                LengthBox.Text = "45";
                LightToggle.IsChecked = true;
                MusicToggle.IsChecked = true;
                if (_editing is null)
                {
                    SetTime(new TimeSpan(4, 0, 0));
                    SetDays(127);
                }

                break;
            case ReminderKind.CheckIn:
                if (_editing is null)
                {
                    SetTime(new TimeSpan(21, 30, 0));
                    SetDays(127);
                }

                break;
            default:
                LengthBox.Text = _state.MeditationMinutes.ToString(CultureInfo.InvariantCulture);
                break;
        }
    }

    private void UpdateFormForKind()
    {
        ReminderKind kind = SelectedKind;
        bool isCheckIn = kind == ReminderKind.CheckIn;
        LengthPanel.Visibility = isCheckIn ? Visibility.Collapsed : Visibility.Visible;
        OptionsPanel.Visibility = isCheckIn ? Visibility.Collapsed : Visibility.Visible;
        MusicPanel.Visibility = !isCheckIn && MusicToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        LightToggle.Visibility = kind == ReminderKind.AmritVela ? Visibility.Collapsed : Visibility.Visible;

        string? note = kind switch
        {
            ReminderKind.AmritVela => L.T("rem_av_note"),
            ReminderKind.CheckIn => L.T("rem_checkin_note"),
            _ => null
        };
        NoteText.Text = note ?? "";
        NoteText.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void MusicToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && MusicPanel is not null)
        {
            UpdateFormForKind();
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!TryReadTime(out TimeSpan time))
        {
            ShowError(L.T("rem_err_time"));
            return;
        }

        int dayMask = ReadDayMask();
        if (dayMask == 0)
        {
            ShowError(L.T("rem_err_days"));
            return;
        }

        ReminderKind kind = SelectedKind;
        int length = 1;
        if (kind != ReminderKind.CheckIn &&
            (!int.TryParse(LengthBox.Text.Trim(), out length) || length is < 1 or > 180))
        {
            ShowError(L.T("rem_err_length"));
            return;
        }

        bool playMusic = kind != ReminderKind.CheckIn && MusicToggle.IsChecked == true;
        bool useDefault = DefaultMusicRadio.IsChecked == true;
        if (playMusic && !useDefault && string.IsNullOrWhiteSpace(_customMusicPath))
        {
            ShowError(L.T("rem_err_music"));
            return;
        }

        string prompt = PromptBox.Text.Trim();
        CustomReminder reminder = _editing ?? new CustomReminder();
        reminder.Kind = kind;
        reminder.TimeOfDay = time.ToString(@"hh\:mm");
        reminder.DayMask = dayMask;
        reminder.DurationMinutes = length;
        reminder.Prompt = IsDefaultPrompt(prompt) ? "" : prompt; // empty = follows the language setting
        reminder.ShowPrompt = ShowMessageToggle.IsChecked == true || kind == ReminderKind.CheckIn;
        reminder.StartMeditation = kind != ReminderKind.CheckIn && (kind == ReminderKind.AmritVela || LightToggle.IsChecked == true);
        reminder.PlayMusic = playMusic;
        reminder.UseDefaultMusic = useDefault;
        reminder.CustomMusicPath = useDefault ? null : _customMusicPath;
        reminder.Name = $"{FormatTime(time)} {FormatDays(dayMask)}";
        reminder.Enabled = true;
        reminder.SkipTodayIfPassed();

        if (_editing is null)
        {
            _state.CustomReminders.Add(reminder);
        }

        _stateStore.Save();
        Changed = true;
        ResetForm();
    }

    private void CancelEdit_Click(object sender, RoutedEventArgs e) => ResetForm();

    private void ChooseMusic_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.T("menu_choose_song"),
            Filter = "Audio|*.mp3;*.wav;*.wma;*.aac;*.m4a|*.*|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            _customMusicPath = dialog.FileName;
            CustomMusicRadio.IsChecked = true;
            MusicPathText.Text = Path.GetFileName(_customMusicPath);
        }
    }

    private void ShowError(string? message)
    {
        ErrorText.Text = message ?? "";
        ErrorText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static bool IsDefaultPrompt(string text) =>
        new[] { "tc_prompt", "av_morning", "checkin_prompt", "custom_prompt" }
            .SelectMany(L.AllLanguages)
            .Append("Pause. Breathe. Return softly.")
            .Contains(text.Trim());

    #endregion

    #region Time and days

    private void SetTime(TimeSpan time)
    {
        int hour12 = time.Hours % 12;
        HourBox.Text = (hour12 == 0 ? 12 : hour12).ToString(CultureInfo.InvariantCulture);
        MinuteBox.Text = time.Minutes.ToString("00", CultureInfo.InvariantCulture);
        (time.Hours >= 12 ? PmRadio : AmRadio).IsChecked = true;
    }

    private bool TryReadTime(out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (!int.TryParse(HourBox.Text.Trim(), out int hour) || hour is < 1 or > 12)
        {
            return false;
        }

        if (!int.TryParse(MinuteBox.Text.Trim(), out int minute) || minute is < 0 or > 59)
        {
            return false;
        }

        int hour24 = hour % 12 + (PmRadio.IsChecked == true ? 12 : 0);
        time = new TimeSpan(hour24, minute, 0);
        return true;
    }

    private void SetDays(int mask)
    {
        for (int i = 0; i < _dayChips.Length; i++)
        {
            _dayChips[i].IsChecked = (mask & (1 << i)) != 0;
        }
    }

    private int ReadDayMask()
    {
        int mask = 0;
        for (int i = 0; i < _dayChips.Length; i++)
        {
            if (_dayChips[i].IsChecked == true)
            {
                mask |= 1 << i;
            }
        }

        return mask;
    }

    private void EveryDay_Click(object sender, RoutedEventArgs e) => SetDays(127);

    private void Weekdays_Click(object sender, RoutedEventArgs e) => SetDays(31);

    private void Weekends_Click(object sender, RoutedEventArgs e) => SetDays(96);

    private void HourBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        int hour = int.TryParse(HourBox.Text, out int h) ? h : 9;
        hour += e.Delta > 0 ? 1 : -1;
        hour = hour > 12 ? 1 : hour < 1 ? 12 : hour;
        HourBox.Text = hour.ToString(CultureInfo.InvariantCulture);
    }

    private void MinuteBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        int minute = int.TryParse(MinuteBox.Text, out int m) ? m : 0;
        minute = ((minute / 5 * 5) + (e.Delta > 0 ? 5 : -5) + 60) % 60;
        MinuteBox.Text = minute.ToString("00", CultureInfo.InvariantCulture);
    }

    private void LengthBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        int length = int.TryParse(LengthBox.Text, out int l) ? l : 3;
        LengthBox.Text = Math.Clamp(length + (e.Delta > 0 ? 1 : -1), 1, 180).ToString(CultureInfo.InvariantCulture);
    }

    private void MinuteBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(MinuteBox.Text, out int minute) && minute is >= 0 and <= 59)
        {
            MinuteBox.Text = minute.ToString("00", CultureInfo.InvariantCulture);
        }
    }

    private void SelectAll_OnFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.TextBox box)
        {
            box.SelectAll();
        }
    }

    public static string FormatTime(TimeSpan time) =>
        DateTime.Today.Add(time).ToString("h:mm tt", CultureInfo.InvariantCulture);

    public static string FormatDays(int mask)
    {
        if (mask == 127) return L.T("rem_everyday");
        if (mask == 31) return L.T("rem_weekdays");
        if (mask == 96) return L.T("rem_weekends");

        string[] keys = ["day_mon", "day_tue", "day_wed", "day_thu", "day_fri", "day_sat", "day_sun"];
        return string.Join(" ", keys.Where((_, i) => (mask & (1 << i)) != 0).Select(L.T));
    }

    #endregion

    #region Window chrome

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    #endregion
}

/// <summary>One card in the reminder list.</summary>
public sealed class ReminderRow : INotifyPropertyChanged
{
    private static readonly Brush TcBadge = Frozen(Color.FromRgb(0xFF, 0xE3, 0xD3));
    private static readonly Brush TcInk = Frozen(Color.FromRgb(0xB8, 0x3E, 0x1C));
    private static readonly Brush AvBadge = Frozen(Color.FromRgb(0xFB, 0xEB, 0xC2));
    private static readonly Brush AvInk = Frozen(Color.FromRgb(0x8A, 0x5A, 0x00));
    private static readonly Brush CheckInBadge = Frozen(Color.FromRgb(0xEA, 0xE6, 0xF8));
    private static readonly Brush CheckInInk = Frozen(Color.FromRgb(0x4B, 0x3F, 0x8F));
    private static readonly Brush CustomBadge = Frozen(Color.FromRgb(0xF3, 0xEC, 0xE7));
    private static readonly Brush CustomInk = Frozen(Color.FromRgb(0x7A, 0x55, 0x46));

    private readonly Action<CustomReminder> _onToggled;

    public ReminderRow(CustomReminder reminder, bool isEditing, Action<CustomReminder> onToggled)
    {
        Reminder = reminder;
        IsEditing = isEditing;
        _onToggled = onToggled;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public CustomReminder Reminder { get; }

    public bool IsEditing { get; }

    public string TimeText => Reminder.TryGetTime(out TimeSpan t) ? CustomReminderWindow.FormatTime(t) : Reminder.TimeOfDay;

    public string DaysText => CustomReminderWindow.FormatDays(Reminder.DayMask);

    public string PromptText
    {
        get
        {
            string prompt = string.IsNullOrWhiteSpace(Reminder.Prompt) ? MainWindow.DefaultPrompt(Reminder.Kind) : Reminder.Prompt;
            return Reminder.Kind is ReminderKind.CheckIn
                ? prompt
                : $"{prompt}  ·  {L.Minutes(Reminder.DurationMinutes)}";
        }
    }

    public string KindText => L.T(Reminder.Kind switch
    {
        ReminderKind.TrafficControl => "kind_tc",
        ReminderKind.AmritVela => "kind_av",
        ReminderKind.CheckIn => "kind_checkin",
        _ => "kind_custom"
    });

    public Brush BadgeBrush => Reminder.Kind switch
    {
        ReminderKind.TrafficControl => TcBadge,
        ReminderKind.AmritVela => AvBadge,
        ReminderKind.CheckIn => CheckInBadge,
        _ => CustomBadge
    };

    public Brush BadgeInk => Reminder.Kind switch
    {
        ReminderKind.TrafficControl => TcInk,
        ReminderKind.AmritVela => AvInk,
        ReminderKind.CheckIn => CheckInInk,
        _ => CustomInk
    };

    public bool Enabled
    {
        get => Reminder.Enabled;
        set
        {
            if (Reminder.Enabled == value)
            {
                return;
            }

            Reminder.Enabled = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Enabled)));
            _onToggled(Reminder);
        }
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
