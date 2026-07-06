using DesktopTCPet.Services;
using System.IO;
using System.Windows;

namespace DesktopTCPet;

public partial class CustomReminderWindow : Window
{
    private readonly PetState _state;
    private readonly PetStateStore _stateStore;
    private string? _customMusicPath;

    public CustomReminderWindow(PetState state, PetStateStore stateStore)
    {
        _state = state;
        _stateStore = stateStore;
        InitializeComponent();
        RefreshList();
    }

    private void ChooseMusic_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose reminder music",
            Filter = "Audio files|*.mp3;*.wav;*.wma;*.aac;*.m4a|All files|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            _customMusicPath = dialog.FileName;
            CustomMusicRadio.IsChecked = true;
            MusicPathText.Text = Path.GetFileName(_customMusicPath);
        }
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (!TryReadTime(out TimeSpan timeOfDay))
        {
            System.Windows.MessageBox.Show(this, "Use a 12-hour time like 09:00 AM or 06:30 PM.", "Invalid time", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        int dayMask = ReadDayMask();
        if (dayMask == 0)
        {
            System.Windows.MessageBox.Show(this, "Choose at least one day.", "No days selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        bool useDefault = DefaultMusicRadio.IsChecked == true;
        bool playMusic = PlayMusicCheckBox.IsChecked == true;
        if (playMusic && !useDefault && string.IsNullOrWhiteSpace(_customMusicPath))
        {
            System.Windows.MessageBox.Show(this, "Choose a custom song, or select the default song.", "Music needed", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string prompt = string.IsNullOrWhiteSpace(PromptTextBox.Text)
            ? "Pause. Breathe. Return softly."
            : PromptTextBox.Text.Trim();

        var reminder = new CustomReminder
        {
            Name = $"{FormatTime(timeOfDay)} {FormatDays(dayMask)} - {prompt}",
            TimeOfDay = timeOfDay.ToString("hh\\:mm"),
            DayMask = dayMask,
            ShowPrompt = ShowPromptCheckBox.IsChecked == true,
            Prompt = prompt,
            StartMeditation = StartAnimationCheckBox.IsChecked == true,
            PlayMusic = playMusic,
            UseDefaultMusic = useDefault,
            CustomMusicPath = useDefault ? null : _customMusicPath
        };

        _state.CustomReminders.Add(reminder);
        _stateStore.Save();
        RefreshList();
    }

    private bool TryReadTime(out TimeSpan timeOfDay)
    {
        timeOfDay = TimeSpan.Zero;

        if (!int.TryParse(HourTextBox.Text, out int hour) || hour is < 1 or > 12)
        {
            return false;
        }

        if (!int.TryParse(MinuteTextBox.Text, out int minute) || minute is < 0 or > 59)
        {
            return false;
        }

        bool isPm = AmPmComboBox.SelectedIndex == 1;
        int hour24 = hour % 12;
        if (isPm)
        {
            hour24 += 12;
        }

        timeOfDay = new TimeSpan(hour24, minute, 0);
        return true;
    }

    private int ReadDayMask()
    {
        int mask = 0;
        if (MondayCheckBox.IsChecked == true) mask |= 1;
        if (TuesdayCheckBox.IsChecked == true) mask |= 2;
        if (WednesdayCheckBox.IsChecked == true) mask |= 4;
        if (ThursdayCheckBox.IsChecked == true) mask |= 8;
        if (FridayCheckBox.IsChecked == true) mask |= 16;
        if (SaturdayCheckBox.IsChecked == true) mask |= 32;
        if (SundayCheckBox.IsChecked == true) mask |= 64;
        return mask;
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (ReminderList.SelectedItem is not CustomReminder reminder)
        {
            return;
        }

        _state.CustomReminders.Remove(reminder);
        _stateStore.Save();
        RefreshList();
    }

    private void Done_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void RefreshList()
    {
        foreach (CustomReminder reminder in _state.CustomReminders)
        {
            if (TimeSpan.TryParse(reminder.TimeOfDay, out TimeSpan timeOfDay))
            {
                reminder.Name = $"{FormatTime(timeOfDay)} {FormatDays(reminder.DayMask)} - {reminder.Prompt}";
            }
        }

        ReminderList.ItemsSource = null;
        ReminderList.ItemsSource = _state.CustomReminders.OrderBy(r => r.TimeOfDay).ToList();
    }

    private static string FormatTime(TimeSpan timeOfDay)
    {
        DateTime dateTime = DateTime.Today.Add(timeOfDay);
        return dateTime.ToString("hh:mm tt");
    }

    private static string FormatDays(int dayMask)
    {
        if (dayMask == 127)
        {
            return "Every day";
        }

        if ((dayMask & 31) == 31 && (dayMask & 96) == 0)
        {
            return "Weekdays";
        }

        if ((dayMask & 96) == 96 && (dayMask & 31) == 0)
        {
            return "Weekends";
        }

        List<string> days = [];
        if ((dayMask & 1) != 0) days.Add("Mon");
        if ((dayMask & 2) != 0) days.Add("Tue");
        if ((dayMask & 4) != 0) days.Add("Wed");
        if ((dayMask & 8) != 0) days.Add("Thu");
        if ((dayMask & 16) != 0) days.Add("Fri");
        if ((dayMask & 32) != 0) days.Add("Sat");
        if ((dayMask & 64) != 0) days.Add("Sun");
        return string.Join(",", days);
    }
}
