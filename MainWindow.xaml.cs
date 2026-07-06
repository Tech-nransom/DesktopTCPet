using DesktopTCPet.Services;
using System.ComponentModel;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Point = System.Windows.Point;

namespace DesktopTCPet;

public partial class MainWindow : Window
{
    private readonly PetState _state;
    private readonly PetStateStore _stateStore;
    private readonly DispatcherTimer _animationTimer;
    private readonly DispatcherTimer _meditationTimer;
    private readonly MediaPlayer _musicPlayer = new();
    private readonly EnergyOverlayWindow _energyOverlay = new();
    private readonly Random _random = new();
    private bool _isMeditating;
    private bool _isMusicPlaying;
    private double _phase;
    private double _meditationBlend;
    private double _targetLeft;
    private double _targetTop;
    private double _restingLeft;
    private double _restingTop;

    public MainWindow(PetState state, PetStateStore stateStore)
    {
        _state = state;
        _stateStore = stateStore;

        InitializeComponent();

        Left = _state.WindowLeft;
        Top = _state.WindowTop;
        _targetLeft = Left;
        _targetTop = Top;
        _restingLeft = Left;
        _restingTop = Top;

        _musicPlayer.MediaEnded += (_, _) =>
        {
            _musicPlayer.Position = TimeSpan.Zero;
            _musicPlayer.Play();
        };

        _animationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _animationTimer.Tick += Animate;
        _animationTimer.Start();

        _meditationTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _meditationTimer.Tick += async (_, _) =>
        {
            await StopMeditation();
        };

        Loaded += (_, _) => Say("Right-click me for breaks, music, and meditation.");
    }

    public void Say(string message, PetEmotion emotion = PetEmotion.Happy)
    {
        BubbleText.Text = message;
        Bubble.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));

        var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        hideTimer.Tick += (_, _) =>
        {
            hideTimer.Stop();
            Bubble.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(300)));
        };
        hideTimer.Start();
    }

    public void NotifyBreakDue()
    {
        _state.Progress.BreaksReminded++;
        _state.Progress.LastBreakReminderUtc = DateTime.UtcNow;
        _stateStore.Save();

        SystemSounds.Asterisk.Play();
        StartMeditation(_state.PlayMusicOnBreak, useDefaultMusic: string.IsNullOrWhiteSpace(_state.MeditationMusicPath));
    }

    public void NotifyCustomReminder(CustomReminder reminder)
    {
        SystemSounds.Asterisk.Play();

        if (reminder.ShowPrompt)
        {
            Say(reminder.Prompt);
        }

        if (reminder.StartMeditation)
        {
            StartMeditation(reminder.PlayMusic, reminder.UseDefaultMusic, reminder.CustomMusicPath, reminder.ShowPrompt ? reminder.Prompt : null);
            return;
        }

        if (reminder.PlayMusic)
        {
            PlayMusic(reminder.UseDefaultMusic, reminder.CustomMusicPath);
        }
    }

    public void ToggleVisibility()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        Show();
        Activate();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _animationTimer.Stop();
        _meditationTimer.Stop();
        _musicPlayer.Stop();
        _energyOverlay.Close();
        PersistPosition();
        base.OnClosing(e);
    }

    private void Animate(object? sender, EventArgs e)
    {
        _phase += 0.055;

        _meditationBlend += ((_isMeditating ? 1 : 0) - _meditationBlend) * 0.055;

        double breath = Math.Sin(_phase);
        BodyScale.ScaleY = 1 + breath * (0.012 + _meditationBlend * 0.028);
        BodyScale.ScaleX = 1 - breath * (0.006 + _meditationBlend * 0.014);
        BodyTilt.Angle = Math.Sin(_phase * 0.55) * (1.4 - _meditationBlend * 1.1);
        PetTilt.Angle = Math.Sin(_phase * 0.42) * (1.2 - _meditationBlend * 1.2);

        Left += (_targetLeft - Left) * 0.08;
        Top += (_targetTop - Top) * 0.08;

        TrackEyes();
        AnimateLightTransform();
    }

    private void AnimateLightTransform()
    {
        double pulse = (Math.Sin(_phase * 1.18) + 1) / 2;
        double petScale = 1 - _meditationBlend * 0.9;

        PetScale.ScaleX = petScale;
        PetScale.ScaleY = petScale;
        PetVisual.Opacity = 1 - _meditationBlend * 0.96;
        EyesLayer.Opacity = 1 - _meditationBlend;

        CenterLight.Opacity = _meditationBlend * (0.62 + pulse * 0.3);
        CenterLightScale.ScaleX = 0.35 + _meditationBlend * (0.52 + pulse * 0.3);
        CenterLightScale.ScaleY = 0.35 + _meditationBlend * (0.52 + pulse * 0.3);
    }

    private void TrackEyes()
    {
        if (_meditationBlend > 0.5)
        {
            return;
        }

        System.Drawing.Point cursor = System.Windows.Forms.Cursor.Position;
        Point cursorInPet = PetVisual.PointFromScreen(new Point(cursor.X, cursor.Y));
        TrackPupil(LeftPupil, cursorInPet, new Point(68.5, 94.5));
        TrackPupil(RightPupil, cursorInPet, new Point(81.5, 94.5));
    }

    private static void TrackPupil(UIElement pupil, Point cursor, Point eyeCenter)
    {
        Vector direction = cursor - eyeCenter;
        if (direction.Length > 1)
        {
            direction.Normalize();
        }

        pupil.RenderTransform = new TranslateTransform(direction.X * 2.9, direction.Y * 2.2);
    }

    private void StartMeditation(bool playMusic, bool useDefaultMusic = true, string? musicPath = null, string? prompt = null)
    {
        if (!_isMeditating)
        {
            _restingLeft = Left;
            _restingTop = Top;
        }

        _isMeditating = true;
        MoveToTopCenter();
        _energyOverlay.Start(new Point(_targetLeft + Width / 2, _targetTop + Height / 2));
        _meditationTimer.Stop();
        _meditationTimer.Start();
        Say(prompt ?? (playMusic ? "Breathe with the light." : "Breathe with the animation."));

        if (playMusic)
        {
            PlayMusic(useDefaultMusic, musicPath);
        }
    }

    private async Task StopMeditation()
    {
        _isMeditating = false;

        _meditationTimer.Stop();
        _energyOverlay.Stop();

        await FadeOutMusicAsync(5);

        _targetLeft = _restingLeft;
        _targetTop = _restingTop;

        Say("Meditation stopped.");
    }
    private void MoveToTopCenter()
    {
        Rect workArea = SystemParameters.WorkArea;
        _targetLeft = workArea.Left + (workArea.Width - Width) / 2;
        _targetTop = workArea.Top + 16;
        Show();
        Activate();
    }

    private void PlayMusic(bool useDefaultMusic = false, string? musicPath = null)
    {
        string path = ResolveMusicPath(useDefaultMusic, musicPath);

        _musicPlayer.Open(new Uri(path));
        _musicPlayer.Volume = 0.45;
        _musicPlayer.Play();
        _isMusicPlaying = true;
    }

    private async Task FadeOutMusicAsync(int fadeSeconds = 5)
    {
        if (!_isMusicPlaying)
            return;

        double originalVolume = _musicPlayer.Volume;

        const int steps = 50;
        int delay = (fadeSeconds * 1000) / steps;

        for (int i = 0; i < steps; i++)
        {
            _musicPlayer.Volume = originalVolume * (1.0 - ((double)(i + 1) / steps));
            await Task.Delay(delay);
        }

        _musicPlayer.Stop();

        // Restore default volume for next playback
        _musicPlayer.Volume = originalVolume;
        _isMusicPlaying = false;
    }

    private string ResolveMusicPath(bool useDefaultMusic, string? musicPath)
    {
        if (useDefaultMusic)
        {
            return DefaultMusicService.GetOrCreateDefaultTrack();
        }

        if (!useDefaultMusic && !string.IsNullOrWhiteSpace(musicPath))
        {
            return musicPath;
        }

        if (!string.IsNullOrWhiteSpace(_state.MeditationMusicPath))
        {
            return _state.MeditationMusicPath;
        }

        return DefaultMusicService.GetOrCreateDefaultTrack();
    }

    private async Task StopMusic()
    {
        _isMusicPlaying = false;
        await FadeOutMusicAsync(5);
    }

    private void PersistPosition()
    {
        if (_isMeditating)
        {
            return;
        }

        _state.WindowLeft = Left;
        _state.WindowTop = Top;
        _stateStore.Save();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            Say(RandomPetLine());
            return;
        }

        DragMove();
        _targetLeft = Left;
        _targetTop = Top;
        _restingLeft = Left;
        _restingTop = Top;
        PersistPosition();
    }

    private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        Root.ContextMenu.PlacementTarget = Root;
        Root.ContextMenu.IsOpen = true;
    }

    private void PetMenu_Opened(object sender, RoutedEventArgs e)
    {
        BreakRemindersMenuItem.IsChecked = _state.BreakRemindersEnabled;
        PlayMusicOnBreakMenuItem.IsChecked = _state.PlayMusicOnBreak;
    }

    private void StartMeditationWithMusic_Click(object sender, RoutedEventArgs e)
    {
        StartMeditation(playMusic: true, useDefaultMusic: string.IsNullOrWhiteSpace(_state.MeditationMusicPath));
    }

    private void StartMeditationAnimationOnly_Click(object sender, RoutedEventArgs e)
    {
        StartMeditation(playMusic: false);
    }

    private async void StopMeditation_Click(object sender, RoutedEventArgs e)
    {
        await StopMeditation();
    }

    private void ChooseMusic_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose meditation music",
            Filter = "Audio files|*.mp3;*.wav;*.wma;*.aac;*.m4a|All files|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            _state.MeditationMusicPath = dialog.FileName;
            _stateStore.Save();
            Say("Meditation music selected.");
        }
    }

    private void PlayMusicOnBreak_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item)
        {
            _state.PlayMusicOnBreak = item.IsChecked;
            _stateStore.Save();
        }
    }

        private bool _isPaused;
    private void PlayPauseMusic_Click(object sender, RoutedEventArgs e)
    {
        if (_isMusicPlaying)
        {
            _musicPlayer.Pause();
            _isMusicPlaying = false;
            _isPaused = true;
        }
        else if (_isPaused)
        {
            _musicPlayer.Play();
            _isMusicPlaying = true;
            _isPaused = false;
        }
        else
        {
            PlayMusic(useDefaultMusic: string.IsNullOrWhiteSpace(_state.MeditationMusicPath));
        }


    }

    private void CustomReminders_Click(object sender, RoutedEventArgs e)
    {
        var window = new CustomReminderWindow(_state, _stateStore)
        {
            Owner = this
        };
        window.ShowDialog();
        Say("Custom reminders updated.");
    }

    private void TakeBreakNow_Click(object sender, RoutedEventArgs e)
    {
        NotifyBreakDue();
    }

    private void SnoozeFive_Click(object sender, RoutedEventArgs e)
    {
        SnoozeBreak(TimeSpan.FromMinutes(5));
    }

    private void SnoozeFifteen_Click(object sender, RoutedEventArgs e)
    {
        SnoozeBreak(TimeSpan.FromMinutes(15));
    }

    private void SnoozeBreak(TimeSpan duration)
    {
        _state.Progress.LastBreakReminderUtc = DateTime.UtcNow.Add(duration - TimeSpan.FromMinutes(_state.BreakReminderMinutes));
        _stateStore.Save();
        Say($"Break snoozed {duration.TotalMinutes:0} minutes.");
    }

    private void BreakReminders_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item)
        {
            _state.BreakRemindersEnabled = item.IsChecked;
            _stateStore.Save();
            Say(item.IsChecked ? "Break reminders on." : "Break reminders off.");
        }
    }

    private void SetInterval25_Click(object sender, RoutedEventArgs e)
    {
        SetReminderMinutes(25);
    }

    private void SetInterval45_Click(object sender, RoutedEventArgs e)
    {
        SetReminderMinutes(45);
    }

    private void SetInterval60_Click(object sender, RoutedEventArgs e)
    {
        SetReminderMinutes(60);
    }

    private void SetReminderMinutes(int minutes)
    {
        _state.BreakReminderMinutes = minutes;
        _stateStore.Save();
        Say($"Breaks every {minutes} minutes.");
    }

    private void HidePet_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Application.Current.Shutdown();
    }

    private string RandomPetLine()
    {
        string[] lines =
        {
            "Tiny pause, deep breath.",
            "The light is ready when you are.",
            "Right-click me for meditation.",
            "Soft focus counts too.",
            "You are a shining spotless diamond!",
            "Don't forget, baba always loves you!"
        };

        return lines[_random.Next(lines.Length)];
    }
}
