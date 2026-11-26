using DesktopTCPet.Services;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace DesktopTCPet;

public enum SessionKind
{
    Free,
    TrafficControl,
    AmritVela,
    Custom
}

/// <param name="MusicPath">Custom track, or null for the default music.</param>
public sealed record MeditationRequest(
    SessionKind Kind,
    double Minutes,
    bool PlayMusic,
    string? MusicPath,
    string? Prompt,
    double FadeInSeconds = 3);

public partial class MainWindow : Window
{
    private static readonly int[] LengthChoices = [1, 3, 5, 10, 15, 20];
    private static readonly int[] IntervalChoices = [25, 45, 60, 90];

    private readonly PetState _state;
    private readonly PetStateStore _stateStore;
    private readonly ChartStore _chart;
    private readonly MusicService _music = new();
    private readonly EnergyOverlayWindow _overlay = new();
    private readonly Random _random = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _bubbleTimer;
    private readonly DispatcherTimer _sessionTimer;
    private readonly DispatcherTimer _offerTimer;
    private BreakReminderService? _reminders;
    private ChartWindow? _chartWindow;

    // Animation state (all frame-rate independent)
    private double _lastFrame;
    private double _time;
    private double _medBlend;
    private double _hover;
    private double _sleep;
    private bool _hovering;
    private double _squash, _squashVel, _squashTarget;
    private double _lift, _liftVel;
    private double _tilt, _tiltVel;
    private double _prevLeft;
    private Vector _pupil;
    private Vector _wander;
    private Point _lastCursor;
    private double _cursorMovedAt;
    private double _nextWander;
    private double _nextBlink = 2;
    private double _blinkStart = -1;
    private bool _doubleBlink;
    private double _idleCheckAt;
    private TimeSpan _userIdle;
    private Point _lightLocal = new(140, 230);

    // Window travel
    private double _targetLeft, _targetTop;
    private double _restingLeft, _restingTop;
    private bool _travelling;
    private bool _dragging;

    // Meditation session
    private bool _isMeditating;
    private MeditationRequest? _session;
    private DateTime _sessionStart;
    private bool _sessionStartedMusic;
    private int _thoughtIndex;
    private double _nextThoughtAt;
    private double _thoughtInterval;

    // Bubble and offers
    private PauseOffer? _offer;
    private int _offerCountdown;
    private DateTime _offerShownAt;
    private int _bubbleVersion;
    private bool _bubbleShown;
    private string? _lastPetLine;

    // Eye rest countdown
    private readonly DispatcherTimer _eyeRestTimer;
    private int _eyeRestLeft;

    private sealed record PauseOffer(string Text, string BeginLabel, Action Begin, int AutoStartSeconds, double Chime = 0.35, int LaterMinutes = 5);

    public MainWindow(PetState state, PetStateStore stateStore, ChartStore chart)
    {
        _state = state;
        _stateStore = stateStore;
        _chart = chart;

        InitializeComponent();
        RestorePosition();
        ApplyPetSize();

        _music.Problem += key => Say(L.T(key));

        _bubbleTimer = new DispatcherTimer();
        _bubbleTimer.Tick += (_, _) => HideBubble();

        _sessionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _sessionTimer.Tick += (_, _) => SessionTick();

        _offerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _offerTimer.Tick += (_, _) => OfferTick();

        _eyeRestTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _eyeRestTimer.Tick += (_, _) => EyeRestTick();

        Root.ContextMenuOpening += (_, _) => BuildMenu();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _isMeditating)
            {
                EndMeditation(completed: false);
            }
        };

        Loaded += OnLoaded;
        CompositionTarget.Rendering += OnFrame;
    }

    public bool IsMeditating => _isMeditating;

    public bool HasPendingOffer => _offer is not null || _eyeRestLeft > 0;

    /// <summary>When the pet last asked something; nudges keep a little distance from each other.</summary>
    public DateTime LastOfferUtc { get; private set; } = DateTime.MinValue;

    public void AttachReminders(BreakReminderService reminders) => _reminders = reminders;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateLayout();
        _lightLocal = CenterLight.TranslatePoint(new Point(CenterLight.ActualWidth / 2, CenterLight.ActualHeight / 2), this);
        _prevLeft = Left;

        bool firstRun = _state.Progress.BreaksReminded == 0 && _state.CustomReminders.Count == 0;
        Say(L.T(firstRun ? "greet_hint" : "greet"), firstRun ? 7 : 3);
    }

    #region Public API used by tray and reminders

    public void ShowPet()
    {
        if (!IsVisible)
        {
            Show();
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
            _liftVel = -140;
        }

        Say(L.T("greet"), 2.5);
    }

    public void HidePet()
    {
        EndMeditation(completed: false);
        ClearOffer();
        StopEyeRest();
        HideBubble();
        PersistPosition();
        Hide();
    }

    public void ToggleVisibility()
    {
        if (IsVisible)
        {
            HidePet();
        }
        else
        {
            ShowPet();
        }
    }

    public void Say(string message, double? seconds = null)
    {
        if (_offer is not null || _eyeRestLeft > 0)
        {
            return;
        }

        ShowBubble(message, withActions: false);
        _bubbleTimer.Stop();
        _bubbleTimer.Interval = TimeSpan.FromSeconds(seconds ?? Math.Clamp(2.2 + message.Length * 0.055, 3, 9));
        _bubbleTimer.Start();
    }

    public void OfferIntervalPause(bool quiet)
    {
        if (_isMeditating)
        {
            return;
        }

        _state.Progress.BreaksReminded++;
        _stateStore.Save();
        _chart.TrafficControlOffered();

        var request = new MeditationRequest(SessionKind.TrafficControl, 1, _state.PlayMusicOnBreak, _state.MeditationMusicPath, L.T("tc_prompt"));
        ShowOffer(new PauseOffer(L.T("offer_interval"), L.T("offer_begin"), () => StartMeditation(request), quiet ? 0 : 12));
    }

    public void PauseNow()
    {
        _chart.TrafficControlOffered();
        StartMeditation(new MeditationRequest(SessionKind.TrafficControl, 1, _state.PlayMusicOnBreak, _state.MeditationMusicPath, L.T("tc_prompt")));
    }

    public void StartFreeMeditation(bool withMusic) =>
        StartMeditation(new MeditationRequest(SessionKind.Free, _state.MeditationMinutes, withMusic, _state.MeditationMusicPath, null));

    public void OfferCare(CareKind kind)
    {
        if (_isMeditating)
        {
            return;
        }

        PauseOffer offer = kind switch
        {
            CareKind.Water => new PauseOffer(Thoughts.Care(kind), L.T("care_done"), () => CareDone(CareKind.Water), 0, 0.22, 10),
            CareKind.Eyes => new PauseOffer(Thoughts.Care(kind), L.T("care_eyes_start"), StartEyeRest, 0, 0.22, 10),
            _ => new PauseOffer(Thoughts.Care(kind), L.T("care_done"), () => CareDone(CareKind.Stretch), 0, 0.22, 10)
        };
        ShowOffer(offer);
    }

    /// <summary>Do a care nudge now, from the menu.</summary>
    public void DoCareNow(CareKind kind)
    {
        _reminders?.ResetCare(kind);
        if (kind == CareKind.Eyes)
        {
            ClearOffer();
            StartEyeRest();
        }
        else
        {
            CareDone(kind);
        }
    }

    private void CareDone(CareKind kind)
    {
        _reminders?.ResetCare(kind);
        _chart.CareDone(kind);
        _squashVel -= 1.2;
        _liftVel = -160;
        Say(kind switch
        {
            CareKind.Water => L.F("care_water_thanks", _chart.Today.Water),
            CareKind.Eyes => L.T("care_eyes_thanks"),
            _ => L.T("care_stretch_thanks")
        }, 3.5);
    }

    private void StartEyeRest()
    {
        if (_isMeditating)
        {
            return;
        }

        if (!IsVisible)
        {
            Show();
        }

        _eyeRestLeft = 20;
        _bubbleTimer.Stop();
        ShowBubble(L.F("care_eyes_count", _eyeRestLeft), withActions: false);
        _eyeRestTimer.Start();
    }

    private void EyeRestTick()
    {
        _eyeRestLeft--;
        if (_eyeRestLeft > 0)
        {
            BubbleText.Text = L.F("care_eyes_count", _eyeRestLeft);
            return;
        }

        _eyeRestTimer.Stop();
        _music.PlayChime(0.2);
        CareDone(CareKind.Eyes);
    }

    private void StopEyeRest()
    {
        if (_eyeRestLeft <= 0)
        {
            return;
        }

        _eyeRestLeft = 0;
        _eyeRestTimer.Stop();
        HideBubble();
    }

    public void NotifyCustomReminder(CustomReminder reminder, bool quiet)
    {
        string prompt = string.IsNullOrWhiteSpace(reminder.Prompt) ? DefaultPrompt(reminder.Kind) : reminder.Prompt;
        string? music = reminder.UseDefaultMusic ? null : reminder.CustomMusicPath;

        switch (reminder.Kind)
        {
            case ReminderKind.CheckIn:
                ShowOffer(new PauseOffer(prompt, L.T("offer_open_chart"), OpenChart, 0));
                return;

            case ReminderKind.AmritVela:
                if (_isMeditating)
                {
                    return;
                }

                StartMeditation(new MeditationRequest(
                    SessionKind.AmritVela,
                    reminder.DurationMinutes,
                    reminder.PlayMusic,
                    music,
                    reminder.ShowPrompt ? prompt : L.T("av_morning"),
                    FadeInSeconds: 20));
                return;
        }

        bool isTrafficControl = reminder.Kind == ReminderKind.TrafficControl;
        if (isTrafficControl)
        {
            _chart.TrafficControlOffered();
            if (_isMeditating)
            {
                // Already in remembrance: that counts.
                _chart.TrafficControlKept();
                return;
            }
        }

        if (reminder.StartMeditation)
        {
            var request = new MeditationRequest(
                isTrafficControl ? SessionKind.TrafficControl : SessionKind.Custom,
                reminder.DurationMinutes,
                reminder.PlayMusic,
                music,
                reminder.ShowPrompt ? prompt : null);
            ShowOffer(new PauseOffer(prompt, L.T("offer_begin"), () => StartMeditation(request), quiet ? 0 : 10));
            return;
        }

        if (!IsVisible)
        {
            Show();
        }

        _music.PlayChime(0.4);
        if (reminder.ShowPrompt)
        {
            Say(prompt, 9);
        }

        if (reminder.PlayMusic)
        {
            _music.Play(music);
        }
    }

    public static string DefaultPrompt(ReminderKind kind) => kind switch
    {
        ReminderKind.TrafficControl => L.T("tc_prompt"),
        ReminderKind.AmritVela => L.T("av_morning"),
        ReminderKind.CheckIn => L.T("checkin_prompt"),
        _ => L.T("custom_prompt")
    };

    public void OpenChart()
    {
        if (_chartWindow is { IsLoaded: true })
        {
            _chartWindow.Activate();
            return;
        }

        _chartWindow = new ChartWindow(_chart, _state);
        _chartWindow.Closed += (_, _) => _chartWindow = null;
        _chartWindow.Show();
        _chartWindow.Activate();
    }

    public void OpenReminders()
    {
        var window = new CustomReminderWindow(_state, _stateStore);
        if (IsVisible)
        {
            window.Owner = this;
        }

        window.ShowDialog();
        if (window.Changed)
        {
            Say(L.T("reminders_saved"));
        }
    }

    #endregion

    #region Frame loop

    private void OnFrame(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _lastFrame, 0, 0.05);
        _lastFrame = now;

        if (!IsVisible)
        {
            return;
        }

        _time += dt;

        if (now >= _idleCheckAt)
        {
            _userIdle = IdleDetector.IdleTime;
            _idleCheckAt = now + 1;
        }

        _medBlend = Ease(_medBlend, _isMeditating ? 1 : 0, _isMeditating ? 1.5 : 2.4, dt);
        bool sleepy = !_isMeditating && !_hovering && _offer is null && _userIdle > TimeSpan.FromMinutes(3);
        _sleep = Ease(_sleep, sleepy ? 1 : 0, sleepy ? 0.8 : 4, dt);
        _hover = Ease(_hover, _hovering && !_isMeditating ? 1 : 0, 10, dt);

        Spring(ref _squash, ref _squashVel, _squashTarget, 260, 12, dt);
        Spring(ref _lift, ref _liftVel, 0, 150, 9, dt);

        double vx = dt > 0 ? (Left - _prevLeft) / dt : 0;
        _prevLeft = Left;
        double sway = Math.Sin(_time * 0.9) * 1.1 * (1 - _medBlend) * (1 - _sleep * 0.7);
        Spring(ref _tilt, ref _tiltVel, Math.Clamp(vx * 0.01, -9, 9) + sway, 90, 10, dt);

        double breath = Math.Sin(_time * Math.PI * 2 / 4.8);
        double breathAmp = 0.010 + _sleep * 0.014;
        double shrink = 1 - _medBlend * 0.9;
        double hoverScale = 1 + _hover * 0.045;
        PetScale.ScaleX = shrink * hoverScale * (1 - _squash * 0.6) * (1 - breath * breathAmp * 0.5);
        PetScale.ScaleY = shrink * hoverScale * (1 + _squash) * (1 + breath * breathAmp);
        PetTilt.Angle = _tilt;
        PetLift.Y = _lift;
        PetVisual.Opacity = 1 - _medBlend * 0.96;
        HoverGlow.Opacity = _hover * 0.9;

        double shadow = Math.Clamp(1 + _lift / 140, 0.4, 1.1) * (1 - _medBlend * 0.6);
        ShadowScale.ScaleX = shadow;
        ShadowScale.ScaleY = shadow;
        Shadow.Opacity = 1 - _medBlend;

        EyesLayer.Opacity = (1 - _medBlend) * (1 - _sleep);
        UpdateEyes(now, dt);

        // The point of light: steady and bright, with only a faint shimmer.
        double shimmer = 0.5 + 0.5 * Math.Sin(_time * 1.7);
        CenterLight.Opacity = _medBlend * (0.9 + shimmer * 0.1);
        double lightScale = 0.3 + _medBlend * (0.95 + shimmer * 0.06);
        CenterLightScale.ScaleX = lightScale;
        CenterLightScale.ScaleY = lightScale;

        if (_travelling && !_dragging)
        {
            double k = 1 - Math.Exp(-3.4 * dt);
            double nextLeft = Left + (_targetLeft - Left) * k;
            double nextTop = Top + (_targetTop - Top) * k;
            if (Math.Abs(_targetLeft - nextLeft) < 0.4 && Math.Abs(_targetTop - nextTop) < 0.4)
            {
                nextLeft = _targetLeft;
                nextTop = _targetTop;
                _travelling = false;
            }

            Left = nextLeft;
            Top = nextTop;
        }

        if (_medBlend > 0.01)
        {
            _overlay.SetSource(LightScreenPoint());
        }
    }

    private void UpdateEyes(double now, double dt)
    {
        if (EyesLayer.Opacity < 0.02)
        {
            return;
        }

        System.Drawing.Point raw = Forms.Cursor.Position;
        var cursor = new Point(raw.X, raw.Y);
        if ((cursor - _lastCursor).Length > 2)
        {
            _lastCursor = cursor;
            _cursorMovedAt = now;
        }

        Vector target;
        if (now - _cursorMovedAt > 5)
        {
            // Cursor resting: let the eyes wander a little on their own.
            if (now >= _nextWander)
            {
                _wander = new Vector((_random.NextDouble() * 2 - 1) * 2.2, (_random.NextDouble() * 2 - 1) * 1.5);
                _nextWander = now + 1.5 + _random.NextDouble() * 2.5;
            }

            target = _wander;
        }
        else
        {
            Point local = PetVisual.PointFromScreen(cursor);
            Vector direction = local - new Point(72.5, 96.5);
            double length = direction.Length;
            if (length > 0.001)
            {
                direction /= length;
            }

            double reach = Math.Min(1, length / 60);
            target = new Vector(direction.X * 2.6 * reach, direction.Y * 2.0 * reach);
        }

        _pupil += (target - _pupil) * (1 - Math.Exp(-14 * dt));
        LeftPupilShift.X = _pupil.X;
        LeftPupilShift.Y = _pupil.Y;
        RightPupilShift.X = _pupil.X;
        RightPupilShift.Y = _pupil.Y;

        double blink = 1;
        if (_blinkStart < 0 && now >= _nextBlink)
        {
            _blinkStart = now;
        }

        if (_blinkStart >= 0)
        {
            double p = (now - _blinkStart) / 0.15;
            if (p >= 1)
            {
                _blinkStart = -1;
                if (!_doubleBlink && _random.NextDouble() < 0.2)
                {
                    _doubleBlink = true;
                    _nextBlink = now + 0.1;
                }
                else
                {
                    _doubleBlink = false;
                    _nextBlink = now + 2.8 + _random.NextDouble() * 3.5;
                }
            }
            else
            {
                blink = 1 - 0.92 * Math.Sin(Math.PI * p);
            }
        }

        EyeBlink.ScaleY = blink;
    }

    private static double Ease(double current, double target, double rate, double dt) =>
        current + (target - current) * (1 - Math.Exp(-rate * dt));

    private static void Spring(ref double x, ref double v, double target, double stiffness, double damping, double dt)
    {
        double a = stiffness * (target - x) - damping * v;
        v += a * dt;
        x += v * dt;
    }

    #endregion

    #region Meditation

    public void StartMeditation(MeditationRequest request)
    {
        ClearOffer();
        StopEyeRest();
        if (!IsVisible)
        {
            Show();
        }

        bool wasMeditating = _isMeditating;
        if (!wasMeditating)
        {
            _restingLeft = _travelling ? _targetLeft : Left;
            _restingTop = _travelling ? _targetTop : Top;
        }

        _isMeditating = true;
        _session = request;
        _sessionStart = DateTime.Now;
        _thoughtIndex = 0;
        _thoughtInterval = Math.Clamp(request.Minutes * 60 / (Thoughts.MeditationCount + 1), 13, 90);
        _nextThoughtAt = 10;
        MeditationHitArea.Visibility = Visibility.Visible;

        MoveToMeditationSpot();
        (_, Rect bounds) = MonitorAt(new Point(_targetLeft + _lightLocal.X, _targetTop + _lightLocal.Y));
        _overlay.Start(LightScreenPoint(), bounds);
        RaiseAboveOverlay();

        _music.PlayChime(0.45);
        if (request.PlayMusic)
        {
            _music.Play(request.MusicPath, request.FadeInSeconds);
            _sessionStartedMusic = true;
        }
        else if (!wasMeditating)
        {
            _sessionStartedMusic = false;
        }

        string? first = request.Prompt;
        if (first is null && _state.GuidedThoughts)
        {
            first = Thoughts.Meditation(_thoughtIndex++);
        }

        if (first is not null)
        {
            Say(first, 8);
        }
        else
        {
            HideBubble();
        }

        _sessionTimer.Start();
    }

    private void SessionTick()
    {
        if (!_isMeditating || _session is null)
        {
            _sessionTimer.Stop();
            return;
        }

        double total = _session.Minutes * 60;
        double elapsed = (DateTime.Now - _sessionStart).TotalSeconds;
        if (elapsed >= total)
        {
            EndMeditation(completed: true);
            return;
        }

        if (_state.GuidedThoughts && elapsed >= _nextThoughtAt && total - elapsed > 10)
        {
            Say(Thoughts.Meditation(_thoughtIndex++), Math.Min(10, _thoughtInterval - 2.5));
            _nextThoughtAt = elapsed + _thoughtInterval;
        }
    }

    public void EndMeditation(bool completed)
    {
        if (!_isMeditating || _session is null)
        {
            return;
        }

        MeditationRequest session = _session;
        double minutes = (DateTime.Now - _sessionStart).TotalMinutes;

        _isMeditating = false;
        _session = null;
        _sessionTimer.Stop();
        MeditationHitArea.Visibility = Visibility.Collapsed;

        _overlay.Stop();
        if (_sessionStartedMusic)
        {
            _ = _music.FadeOutAsync(completed ? 6 : 3);
        }

        _sessionStartedMusic = false;
        _music.PlayChime(0.4);

        _targetLeft = _restingLeft;
        _targetTop = _restingTop;
        _travelling = true;

        if (minutes >= 0.2)
        {
            _chart.AddMeditation(minutes);
        }

        if (session.Kind == SessionKind.TrafficControl && (completed || minutes >= 0.75))
        {
            _chart.TrafficControlKept();
        }

        if (session.Kind == SessionKind.AmritVela && (completed || minutes >= 5))
        {
            _chart.AmritVelaAttended();
        }

        string text = Thoughts.Closing();
        if (minutes >= 1)
        {
            text += "\n" + L.F("med_today", L.Minutes(_chart.Today.MeditationMinutes));
        }

        Say(text, 7);
    }

    private void MoveToMeditationSpot()
    {
        (Rect work, _) = MonitorAt(LightScreenPoint());
        _targetLeft = work.Left + work.Width / 2 - _lightLocal.X;
        _targetTop = work.Top + 4;
        _travelling = true;
    }

    private Point LightScreenPoint() => new(Left + _lightLocal.X, Top + _lightLocal.Y);

    /// <summary>Work area and full bounds of the monitor containing a point, in WPF units.</summary>
    private (Rect Work, Rect Bounds) MonitorAt(Point dip)
    {
        PresentationSource? source = PresentationSource.FromVisual(this);
        Matrix toDevice = source?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
        Matrix fromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;

        Point device = toDevice.Transform(dip);
        Forms.Screen screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)device.X, (int)device.Y));

        Rect Convert(System.Drawing.Rectangle r) =>
            new(fromDevice.Transform(new Point(r.Left, r.Top)), fromDevice.Transform(new Point(r.Right, r.Bottom)));

        return (Convert(screen.WorkingArea), Convert(screen.Bounds));
    }

    private void RaiseAboveOverlay()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    #endregion

    #region Bubble and offers

    private void ShowBubble(string text, bool withActions)
    {
        _bubbleVersion++;
        BubbleText.Text = text;
        BubbleActions.Visibility = withActions ? Visibility.Visible : Visibility.Collapsed;
        BubbleHost.Visibility = Visibility.Visible;

        var pop = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut };
        var soft = new CubicEase { EasingMode = EasingMode.EaseOut };
        if (!_bubbleShown)
        {
            BubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.82, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = pop });
            BubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.82, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = pop });
            BubbleShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = soft });
        }
        else
        {
            BubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = pop });
            BubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = pop });
            BubbleShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)) { EasingFunction = soft });
        }

        BubbleHost.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
        _bubbleShown = true;
    }

    private void HideBubble()
    {
        _bubbleTimer.Stop();
        if (!_bubbleShown)
        {
            return;
        }

        _bubbleShown = false;
        int version = ++_bubbleVersion;
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseIn };
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (version == _bubbleVersion)
            {
                BubbleHost.Visibility = Visibility.Collapsed;
            }
        };
        BubbleHost.BeginAnimation(OpacityProperty, fade);
        BubbleShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
    }

    private void ShowOffer(PauseOffer offer)
    {
        if (_isMeditating)
        {
            return;
        }

        if (!IsVisible)
        {
            Show();
        }

        _offer = offer;
        _offerCountdown = offer.AutoStartSeconds;
        _offerShownAt = DateTime.Now;
        LastOfferUtc = DateTime.UtcNow;
        OfferLaterButton.Content = L.T("offer_later");
        OfferSkipButton.Content = L.T("offer_skip");
        UpdateBeginLabel();

        _bubbleTimer.Stop();
        ShowBubble(offer.Text, withActions: true);
        _liftVel = -120;
        _music.PlayChime(offer.Chime);
        _offerTimer.Start();
    }

    private void UpdateBeginLabel()
    {
        if (_offer is null)
        {
            return;
        }

        OfferBeginButton.Content = _offer.AutoStartSeconds > 0
            ? L.F("offer_begin_in", _offerCountdown)
            : _offer.BeginLabel;
    }

    private void OfferTick()
    {
        if (_offer is null)
        {
            _offerTimer.Stop();
            return;
        }

        if (_offer.AutoStartSeconds > 0)
        {
            _offerCountdown--;
            if (_offerCountdown <= 0)
            {
                PauseOffer offer = _offer;
                ClearOffer();
                offer.Begin();
                return;
            }

            UpdateBeginLabel();
        }
        else if (DateTime.Now - _offerShownAt > TimeSpan.FromMinutes(5))
        {
            // Nobody answered; let it go quietly.
            ClearOffer();
            HideBubble();
        }
    }

    private void ClearOffer()
    {
        _offer = null;
        _offerTimer.Stop();
        BubbleActions.Visibility = Visibility.Collapsed;
    }

    private void OfferBegin_Click(object sender, RoutedEventArgs e)
    {
        PauseOffer? offer = _offer;
        ClearOffer();
        HideBubble();
        offer?.Begin();
    }

    private void OfferLater_Click(object sender, RoutedEventArgs e)
    {
        PauseOffer? offer = _offer;
        ClearOffer();
        if (offer is null)
        {
            return;
        }

        Say(L.F("snoozed", offer.LaterMinutes));
        var retry = new DispatcherTimer { Interval = TimeSpan.FromMinutes(offer.LaterMinutes) };
        retry.Tick += (_, _) =>
        {
            retry.Stop();
            if (!_isMeditating && !HasPendingOffer && IsVisible && !_state.IsQuietByChoice)
            {
                ShowOffer(offer);
            }
        };
        retry.Start();
    }

    private void OfferSkip_Click(object sender, RoutedEventArgs e)
    {
        ClearOffer();
        Say(L.T("skipped"), 2.5);
    }

    private void Bubble_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_offer is null)
        {
            HideBubble();
        }
    }

    #endregion

    #region Mouse

    private void Pet_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        if (_isMeditating)
        {
            if (e.ClickCount >= 2)
            {
                EndMeditation(completed: false);
            }
            else
            {
                Say(L.T("med_double_click"), 3);
            }

            return;
        }

        if (e.ClickCount == 2)
        {
            _liftVel = -260;
            _squashVel -= 1.5;
            string line = Thoughts.PetLine(_lastPetLine);
            _lastPetLine = line;
            Say(line);
            return;
        }

        double startLeft = Left;
        double startTop = Top;
        _squashTarget = -0.07;
        _dragging = true;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }

        _dragging = false;
        _squashTarget = 0;
        _squashVel += 1.1;

        if (Math.Abs(Left - startLeft) > 2 || Math.Abs(Top - startTop) > 2)
        {
            _travelling = false;
            _targetLeft = Left;
            _targetTop = Top;
            _restingLeft = Left;
            _restingTop = Top;
            PersistPosition();
        }
    }

    private void Pet_MouseEnter(object sender, MouseEventArgs e) => _hovering = true;

    private void Pet_MouseLeave(object sender, MouseEventArgs e) => _hovering = false;

    #endregion

    #region Menu

    private void BuildMenu()
    {
        ItemCollection items = PetMenu.Items;
        items.Clear();

        if (_isMeditating)
        {
            items.Add(Item(L.T("menu_stop"), "", () => EndMeditation(completed: false)));
            items.Add(new Separator());
        }
        else
        {
            MenuItem meditate = Item(L.T("menu_meditate"), "");
            meditate.Items.Add(Item(L.T("menu_with_music"), "", () => StartFreeMeditation(true)));
            meditate.Items.Add(Item(L.T("menu_silent"), "", () => StartFreeMeditation(false)));
            meditate.Items.Add(new Separator());
            foreach (int minutes in LengthChoices)
            {
                meditate.Items.Add(Check(MinutesLabel(minutes), _state.MeditationMinutes == minutes, () => SetLength(minutes)));
            }

            items.Add(meditate);
        }

        MenuItem music = Item(L.T("menu_music"), "");
        if (_music.IsPlaying)
        {
            music.Items.Add(Item(L.T("menu_pause"), "", _music.Pause));
            music.Items.Add(Item(L.T("menu_stop_music"), "", () => _ = _music.FadeOutAsync(2)));
        }
        else if (_music.IsPaused)
        {
            music.Items.Add(Item(L.T("menu_resume"), "", _music.Resume));
            music.Items.Add(Item(L.T("menu_stop_music"), "", () => _ = _music.FadeOutAsync(0)));
        }
        else
        {
            music.Items.Add(Item(L.T("menu_play"), "", () => _music.Play(_state.MeditationMusicPath)));
        }

        music.Items.Add(new Separator());
        string songLabel = string.IsNullOrWhiteSpace(_state.MeditationMusicPath)
            ? L.T("menu_choose_song")
            : $"{L.T("menu_choose_song")}  ({Path.GetFileNameWithoutExtension(_state.MeditationMusicPath)})";
        music.Items.Add(Item(songLabel, "", ChooseMusic));
        music.Items.Add(Check(L.T("menu_default_song"), string.IsNullOrWhiteSpace(_state.MeditationMusicPath), UseDefaultMusic));
        music.Items.Add(Check(L.T("menu_music_on_pause"), _state.PlayMusicOnBreak, () =>
        {
            _state.PlayMusicOnBreak = !_state.PlayMusicOnBreak;
            _stateStore.Save();
        }));
        items.Add(music);

        MenuItem trafficControl = Item(L.T("menu_tc"), "");
        trafficControl.Items.Add(Item(L.T("menu_pause_now"), "", PauseNow));
        if (_state.BreakRemindersEnabled && _reminders?.NextPauseIn is TimeSpan next)
        {
            MenuItem info = Item(L.F("menu_next_pause", L.Minutes(Math.Ceiling(next.TotalMinutes))), "");
            info.IsEnabled = false;
            trafficControl.Items.Add(info);
            trafficControl.Items.Add(Item(L.F("menu_snooze", 5), "", () => Snooze(5)));
            trafficControl.Items.Add(Item(L.F("menu_snooze", 15), "", () => Snooze(15)));
        }

        trafficControl.Items.Add(new Separator());
        trafficControl.Items.Add(Check(L.T("menu_regular"), _state.BreakRemindersEnabled, ToggleRegularPauses));
        foreach (int minutes in IntervalChoices)
        {
            trafficControl.Items.Add(Check(L.F("menu_every", minutes), _state.BreakRemindersEnabled && _state.BreakReminderMinutes == minutes, () => SetInterval(minutes)));
        }

        items.Add(trafficControl);

        MenuItem care = Item(L.T("menu_care"), "");
        care.Items.Add(CareMenu(CareKind.Water, "menu_water", "menu_water_now", "", [30, 45, 60, 90]));
        care.Items.Add(CareMenu(CareKind.Eyes, "menu_eyes", "menu_eyes_now", "", [20, 30, 45, 60]));
        care.Items.Add(CareMenu(CareKind.Stretch, "menu_stretch", "menu_stretch_now", "", [30, 45, 60, 90]));
        items.Add(care);

        MenuItem quiet = Item(L.T("menu_quiet"), "");
        if (_state.IsQuietByChoice && _state.QuietUntilUtc is DateTime until)
        {
            MenuItem quietInfo = Item(L.F("menu_quiet_until", until.ToLocalTime().ToString("t")), "");
            quietInfo.IsEnabled = false;
            quiet.Items.Add(quietInfo);
            quiet.Items.Add(Item(L.T("menu_quiet_end"), "", () => SetQuiet(null)));
        }
        else
        {
            quiet.Items.Add(Item(L.F("menu_quiet_for", MinutesLabel(30)), "", () => SetQuiet(TimeSpan.FromMinutes(30))));
            quiet.Items.Add(Item(L.T("menu_quiet_1h"), "", () => SetQuiet(TimeSpan.FromHours(1))));
            quiet.Items.Add(Item(L.T("menu_quiet_2h"), "", () => SetQuiet(TimeSpan.FromHours(2))));
            quiet.Items.Add(Item(L.T("menu_quiet_today"), "", () => SetQuiet(DateTime.Today.AddDays(1) - DateTime.Now)));
        }

        quiet.Items.Add(new Separator());
        quiet.Items.Add(Check(L.T("menu_quiet_night"), _state.QuietAtNight, () =>
        {
            _state.QuietAtNight = !_state.QuietAtNight;
            _stateStore.Save();
        }));
        items.Add(quiet);
        items.Add(Item(L.T("menu_reminders"), "", OpenReminders));
        items.Add(Item(L.T("menu_chart"), "", OpenChart));
        items.Add(new Separator());

        items.Add(Check(L.T("menu_thoughts"), _state.GuidedThoughts, () =>
        {
            _state.GuidedThoughts = !_state.GuidedThoughts;
            _stateStore.Save();
            Say(L.T(_state.GuidedThoughts ? "thoughts_on" : "thoughts_off"));
        }));

        MenuItem language = Item(L.T("menu_language"), "");
        language.Items.Add(Check("English", !L.IsHindi, () => SetLanguage("en")));
        language.Items.Add(Check("हिन्दी", L.IsHindi, () => SetLanguage("hi")));
        items.Add(language);

        MenuItem size = Item(L.T("menu_size"), "");
        foreach (string choice in new[] { "small", "medium", "large" })
        {
            size.Items.Add(Check(L.T("size_" + choice), _state.PetSize == choice, () => SetPetSize(choice)));
        }

        items.Add(size);

        bool startup = StartupService.IsEnabled;
        items.Add(Check(L.T("menu_startup"), startup, () =>
        {
            bool ok = StartupService.TrySet(!startup);
            Say(L.T(!ok ? "startup_failed" : startup ? "startup_off" : "startup_on"));
        }));

        items.Add(new Separator());
        items.Add(Item(L.T("menu_hide"), "", HidePet));
        items.Add(Item(L.T("menu_exit"), "", () => System.Windows.Application.Current.Shutdown()));
    }

    private static MenuItem Item(string header, string glyph, Action? click = null)
    {
        var item = new MenuItem { Header = header, Tag = glyph };
        if (click is not null)
        {
            item.Click += (_, _) => click();
        }

        return item;
    }

    private static MenuItem Check(string header, bool isChecked, Action click)
    {
        MenuItem item = Item(header, "", click);
        item.IsChecked = isChecked;
        return item;
    }

    private MenuItem CareMenu(CareKind kind, string titleKey, string nowKey, string glyph, int[] intervals)
    {
        CareNudge nudge = _state.Care.For(kind);
        MenuItem menu = Item(L.T(titleKey), glyph);
        menu.Items.Add(Item(L.T(nowKey), "", () => DoCareNow(kind)));
        bool quietNow = _state.IsQuietByChoice || _state.IsNightQuiet(DateTime.Now);
        if (nudge.Enabled && _reminders?.NextCareIn(kind) is TimeSpan next)
        {
            MenuItem info = Item(quietNow ? L.T("menu_care_quiet") : L.F("menu_care_next", L.Minutes(Math.Ceiling(next.TotalMinutes))), "");
            info.IsEnabled = false;
            menu.Items.Add(info);
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(Check(L.T("menu_care_remind"), nudge.Enabled, () =>
        {
            nudge.Enabled = !nudge.Enabled;
            _reminders?.ResetCare(kind);
            _stateStore.Save();
            Say(L.T(nudge.Enabled ? "care_on" : "care_off"), 2.5);
        }));

        foreach (int minutes in intervals)
        {
            menu.Items.Add(Check(L.F("menu_every", minutes), nudge.Enabled && nudge.Minutes == minutes, () =>
            {
                nudge.Minutes = minutes;
                nudge.Enabled = true;
                _reminders?.ResetCare(kind);
                _stateStore.Save();
                Say(L.F("care_interval_set", minutes), 2.5);
            }));
        }

        return menu;
    }

    private void SetQuiet(TimeSpan? duration)
    {
        if (duration is TimeSpan span)
        {
            _state.QuietUntilUtc = DateTime.UtcNow.Add(span);
            ClearOffer();
            HideBubble();
            Say(L.F("quiet_on", _state.QuietUntilUtc.Value.ToLocalTime().ToString("t")));
        }
        else
        {
            _state.QuietUntilUtc = null;
            Say(L.T("quiet_off"));
        }

        _stateStore.Save();
    }

    /// <summary>Tray menu: quiet for an hour, or end quiet.</summary>
    public bool IsQuiet => _state.IsQuietByChoice;

    public void ToggleQuietHour() => SetQuiet(_state.IsQuietByChoice ? null : TimeSpan.FromHours(1));

    private void SetPetSize(string size)
    {
        _state.PetSize = size;
        _stateStore.Save();
        ApplyPetSize();
        _liftVel = -180;
    }

    private void ApplyPetSize()
    {
        double s = _state.PetSize switch { "small" => 0.62, "large" => 0.98, _ => 0.8 };
        double r = s / 0.8;
        PetSize.ScaleX = PetSize.ScaleY = s;
        Shadow.Width = 92 * r;
        Shadow.Height = 16 * r;
        HoverGlow.Width = HoverGlow.Height = 150 * r;
        CenterLight.Margin = MeditationHitArea.Margin = new Thickness(0, 12 * r, 0, 0);
        // Keep the bubble just above the pet's head: stage margin + half the stage + half the pet.
        BubbleHost.Margin = new Thickness(0, 0, 0, 6 + 100 + 178 * s / 2 - 5);

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (CenterLight.ActualWidth > 0)
            {
                _lightLocal = CenterLight.TranslatePoint(new Point(CenterLight.ActualWidth / 2, CenterLight.ActualHeight / 2), this);
            }
        });
    }

    private static string MinutesLabel(int minutes) =>
        minutes == 1 ? L.T("minute_label") : L.F("minutes_label", minutes);

    private void SetLength(int minutes)
    {
        _state.MeditationMinutes = minutes;
        _stateStore.Save();
        Say(L.F("length_set", MinutesLabel(minutes)));
    }

    private void SetInterval(int minutes)
    {
        _state.BreakReminderMinutes = minutes;
        _state.BreakRemindersEnabled = true;
        _state.Progress.LastBreakReminderUtc = DateTime.UtcNow;
        _stateStore.Save();
        Say(L.F("interval_set", minutes));
    }

    private void ToggleRegularPauses()
    {
        _state.BreakRemindersEnabled = !_state.BreakRemindersEnabled;
        _state.Progress.LastBreakReminderUtc = DateTime.UtcNow;
        _stateStore.Save();
        Say(L.T(_state.BreakRemindersEnabled ? "interval_on" : "interval_off"));
    }

    private void Snooze(int minutes)
    {
        _reminders?.Snooze(TimeSpan.FromMinutes(minutes));
        Say(L.F("snoozed", minutes));
    }

    private void SetLanguage(string language)
    {
        _state.Language = language;
        L.Lang = language;
        _stateStore.Save();
        Say(L.T("language_set"));
    }

    private void ChooseMusic()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.T("menu_choose_song"),
            Filter = "Audio|*.mp3;*.wav;*.wma;*.aac;*.m4a|*.*|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _state.MeditationMusicPath = dialog.FileName;
        _stateStore.Save();
        Say(L.F("music_selected", Path.GetFileNameWithoutExtension(dialog.FileName)));
        if (_music.IsPlaying)
        {
            _music.Play(_state.MeditationMusicPath, 1.5);
        }
    }

    private void UseDefaultMusic()
    {
        _state.MeditationMusicPath = null;
        _stateStore.Save();
        Say(L.T("music_default"));
        if (_music.IsPlaying)
        {
            _music.Play(null, 1.5);
        }
    }

    #endregion

    #region Position

    private void RestorePosition()
    {
        Rect work = SystemParameters.WorkArea;
        double left = _state.WindowLeft ?? work.Right - Width - 24;
        double top = _state.WindowTop ?? work.Bottom - Height;

        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        // If the monitor it was on is gone, bring the pet back where it can be seen.
        if (!virtualScreen.Contains(new Point(left + Width / 2, top + Height * 0.7)))
        {
            left = work.Right - Width - 24;
            top = work.Bottom - Height;
        }

        Left = left;
        Top = top;
        _targetLeft = _restingLeft = left;
        _targetTop = _restingTop = top;
    }

    private void PersistPosition()
    {
        _state.WindowLeft = _isMeditating ? _restingLeft : _travelling ? _targetLeft : Left;
        _state.WindowTop = _isMeditating ? _restingTop : _travelling ? _targetTop : Top;
        _stateStore.Save();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        CompositionTarget.Rendering -= OnFrame;
        _bubbleTimer.Stop();
        _sessionTimer.Stop();
        _offerTimer.Stop();
        PersistPosition();
        _overlay.Close();
        _chartWindow?.Close();
        base.OnClosing(e);
    }

    #endregion
}
