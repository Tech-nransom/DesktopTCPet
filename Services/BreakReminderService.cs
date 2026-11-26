using System.Windows.Threading;

namespace DesktopTCPet.Services;

/// <summary>
/// Drives regular Traffic Control pauses and fixed-time reminders (Traffic Control times,
/// Amrit Vela, evening chart, custom). Checks every few seconds, but tolerates late ticks:
/// a reminder fires any time within its grace window, once per day.
/// </summary>
public sealed class BreakReminderService : IDisposable
{
    private static readonly TimeSpan AwayThreshold = TimeSpan.FromMinutes(5);

    private readonly MainWindow _petWindow;
    private readonly PetState _state;
    private readonly PetStateStore _stateStore;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<CareKind, DateTime> _careLast = [];
    private DateTime _lastTickUtc;

    public BreakReminderService(MainWindow petWindow, PetState state, PetStateStore stateStore)
    {
        _petWindow = petWindow;
        _state = state;
        _stateStore = stateStore;
        _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += (_, _) => Tick();
    }

    /// <summary>Time until the next regular pause, or null when regular pauses are off.</summary>
    public TimeSpan? NextPauseIn
    {
        get
        {
            if (!_state.BreakRemindersEnabled || _state.Progress.LastBreakReminderUtc == DateTime.MinValue)
            {
                return null;
            }

            TimeSpan remaining = _state.Progress.LastBreakReminderUtc
                .AddMinutes(_state.BreakReminderMinutes) - DateTime.UtcNow;
            return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
        }
    }

    /// <summary>Time until the next nudge of this kind, or null when it is off.</summary>
    public TimeSpan? NextCareIn(CareKind kind)
    {
        CareNudge nudge = _state.Care.For(kind);
        if (!nudge.Enabled)
        {
            return null;
        }

        TimeSpan remaining = _careLast.GetValueOrDefault(kind, DateTime.UtcNow).AddMinutes(nudge.Minutes) - DateTime.UtcNow;
        return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
    }

    /// <summary>Restart the clock for one nudge (after changing its interval, or doing it early).</summary>
    public void ResetCare(CareKind kind) => _careLast[kind] = DateTime.UtcNow;

    public void Start()
    {
        foreach (CareKind kind in Enum.GetValues<CareKind>())
        {
            _careLast[kind] = DateTime.UtcNow;
        }

        // Don't fire a pause the moment the app starts: count from now.
        _state.Progress.LastBreakReminderUtc = DateTime.UtcNow;
        _stateStore.Save();
        _lastTickUtc = DateTime.UtcNow;
        _timer.Start();
    }

    public void Snooze(TimeSpan duration)
    {
        _state.Progress.LastBreakReminderUtc =
            DateTime.UtcNow.Add(duration - TimeSpan.FromMinutes(_state.BreakReminderMinutes));
        _stateStore.Save();
    }

    private void Tick()
    {
        DateTime nowUtc = DateTime.UtcNow;

        // A long gap between ticks means the PC slept; treat that as having been away.
        bool resumed = nowUtc - _lastTickUtc > TimeSpan.FromMinutes(2);
        _lastTickUtc = nowUtc;

        TimeSpan idle = IdleDetector.IdleTime;
        bool fullscreen = IdleDetector.IsForegroundFullscreen();

        if (_state.QuietUntilUtc is DateTime until && until <= nowUtc)
        {
            _state.QuietUntilUtc = null;
            _stateStore.Save();
        }

        bool quiet = _state.IsQuietByChoice || _state.IsNightQuiet(DateTime.Now);

        CheckFixedReminders(idle, fullscreen);
        CheckRegularPause(nowUtc, idle, resumed, fullscreen, quiet);
        CheckCare(nowUtc, idle, resumed, fullscreen, quiet);
    }

    private void CheckCare(DateTime nowUtc, TimeSpan idle, bool resumed, bool fullscreen, bool quiet)
    {
        bool away = resumed || idle >= AwayThreshold;
        foreach (CareKind kind in Enum.GetValues<CareKind>())
        {
            CareNudge nudge = _state.Care.For(kind);
            if (!nudge.Enabled)
            {
                continue;
            }

            // Being away or in meditation already rests the eyes and body. Water keeps its own clock.
            if (quiet || ((away || _petWindow.IsMeditating) && kind != CareKind.Water))
            {
                _careLast[kind] = nowUtc;
                continue;
            }

            if (nowUtc - _careLast.GetValueOrDefault(kind, nowUtc) < TimeSpan.FromMinutes(nudge.Minutes))
            {
                continue;
            }

            // Due: wait for a calm moment. Someone at the keyboard, nothing else on screen,
            // and a little space after the last question.
            if (!_petWindow.IsVisible || _petWindow.IsMeditating || _petWindow.HasPendingOffer || fullscreen || idle > TimeSpan.FromSeconds(90)
                || nowUtc - _petWindow.LastOfferUtc < TimeSpan.FromMinutes(3))
            {
                continue;
            }

            _careLast[kind] = nowUtc;
            _petWindow.OfferCare(kind);
            return;
        }
    }

    private void CheckRegularPause(DateTime nowUtc, TimeSpan idle, bool resumed, bool fullscreen, bool quiet)
    {
        if (!_state.BreakRemindersEnabled)
        {
            return;
        }

        // Already pausing, already asked, quiet, or away from the desk: the clock restarts from now.
        if (_petWindow.IsMeditating || _petWindow.HasPendingOffer || quiet || resumed || idle >= AwayThreshold)
        {
            _state.Progress.LastBreakReminderUtc = nowUtc;
            return;
        }

        if (nowUtc - _state.Progress.LastBreakReminderUtc < TimeSpan.FromMinutes(_state.BreakReminderMinutes))
        {
            return;
        }

        if (fullscreen)
        {
            // Presenting or watching something; wait until it's over.
            return;
        }

        _state.Progress.LastBreakReminderUtc = nowUtc;
        _stateStore.Save();
        _petWindow.OfferIntervalPause(quiet: false);
    }

    private void CheckFixedReminders(TimeSpan idle, bool fullscreen)
    {
        DateTime now = DateTime.Now;
        DateOnly today = DateOnly.FromDateTime(now);

        foreach (CustomReminder reminder in _state.CustomReminders.Where(r => r.Enabled).ToList())
        {
            if (reminder.LastTriggeredDate == today || !reminder.RunsOn(now.DayOfWeek) || !reminder.TryGetTime(out TimeSpan time))
            {
                continue;
            }

            DateTime due = today.ToDateTime(TimeOnly.MinValue).Add(time);
            TimeSpan grace = reminder.Kind switch
            {
                ReminderKind.TrafficControl => TimeSpan.FromMinutes(10),
                ReminderKind.CheckIn => TimeSpan.FromHours(3),
                _ => TimeSpan.FromMinutes(30)
            };

            if (now < due || now - due > grace)
            {
                continue;
            }

            reminder.LastTriggeredDate = today;
            _stateStore.Save();

            // "Quiet for a while" covers everything except Amrit Vela.
            if (_state.IsQuietByChoice && reminder.Kind != ReminderKind.AmritVela)
            {
                continue;
            }

            // Nobody at the desk for a Traffic Control pause: let it pass quietly.
            if (reminder.Kind == ReminderKind.TrafficControl && idle >= TimeSpan.FromMinutes(10))
            {
                continue;
            }

            _petWindow.NotifyCustomReminder(reminder, quiet: fullscreen);
        }
    }

    public void Dispose() => _timer.Stop();
}
