using System.Windows.Threading;

namespace DesktopTCPet.Services;

public sealed class BreakReminderService : IDisposable
{
    private readonly MainWindow _petWindow;
    private readonly PetState _state;
    private readonly PetStateStore _stateStore;
    private readonly DispatcherTimer _timer;

    public BreakReminderService(MainWindow petWindow, PetState state, PetStateStore stateStore)
    {
        _petWindow = petWindow;
        _state = state;
        _stateStore = stateStore;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _timer.Tick += CheckReminder;
    }

    public void Start()
    {
        _timer.Start();
    }

    public void Snooze(TimeSpan duration)
    {
        _state.Progress.LastBreakReminderUtc = DateTime.UtcNow.Add(duration - TimeSpan.FromMinutes(_state.BreakReminderMinutes));
        _stateStore.Save();
        _petWindow.Say("Break snoozed.", PetEmotion.Sleepy);
    }

    private void CheckReminder(object? sender, EventArgs e)
    {
        CheckCustomReminders();

        if (!_state.BreakRemindersEnabled)
        {
            return;
        }

        if (_state.Progress.LastBreakReminderUtc == DateTime.MinValue)
        {
            _state.Progress.LastBreakReminderUtc = DateTime.UtcNow;
            _stateStore.Save();
            return;
        }

        if (DateTime.UtcNow - _state.Progress.LastBreakReminderUtc >= TimeSpan.FromMinutes(_state.BreakReminderMinutes))
        {
            _petWindow.NotifyBreakDue();
        }
    }

    private void CheckCustomReminders()
    {
        DateTime now = DateTime.Now;
        DateOnly today = DateOnly.FromDateTime(now);

        foreach (CustomReminder reminder in _state.CustomReminders.Where(r => r.Enabled))
        {
            if (reminder.DayMask == 0)
            {
                reminder.DayMask = 127;
            }

            if (!reminder.RunsOn(now.DayOfWeek))
            {
                continue;
            }

            if (!TimeSpan.TryParse(reminder.TimeOfDay, out TimeSpan timeOfDay))
            {
                continue;
            }

            DateTime due = today.ToDateTime(TimeOnly.MinValue).Add(timeOfDay);
            if (now < due || now - due > _timer.Interval || reminder.LastTriggeredDate == today)
            {
                continue;
            }

            reminder.LastTriggeredDate = today;
            _stateStore.Save();
            _petWindow.NotifyCustomReminder(reminder);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
    }
}
