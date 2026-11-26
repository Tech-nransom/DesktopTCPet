using DesktopTCPet.Services;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Brush = System.Windows.Media.Brush;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using RadioButton = System.Windows.Controls.RadioButton;

namespace DesktopTCPet;

/// <summary>A quiet, private daily chart: no scores, no streaks.</summary>
public partial class ChartWindow : Window
{
    private readonly ChartStore _chart;
    private readonly PetState _state;
    private readonly List<RadioButton> _ratings = [];

    public ChartWindow(ChartStore chart, PetState state)
    {
        _chart = chart;
        _state = state;
        InitializeComponent();

        CultureInfo culture = L.IsHindi ? new CultureInfo("hi-IN") : CultureInfo.CurrentCulture;
        DateText.Text = DateTime.Now.ToString("dddd, d MMMM", culture);

        for (int i = 1; i <= 5; i++)
        {
            var radio = new RadioButton
            {
                GroupName = "Rating",
                Style = (Style)FindResource("Segment"),
                Content = L.T($"rating_{i}"),
                Tag = i
            };
            _ratings.Add(radio);
            RatingPanel.Children.Add(radio);
        }

        DayChart today = _chart.Today;
        if (today.Rating is int rating && rating is >= 1 and <= 5)
        {
            _ratings[rating - 1].IsChecked = true;
        }

        NoteBox.Text = today.Note ?? "";

        Refresh();
        _chart.Changed += Refresh;
        Closed += (_, _) => _chart.Changed -= Refresh;
        Loaded += (_, _) => AnimateIn();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    private void Refresh()
    {
        DayChart today = _chart.Today;
        MinutesText.Text = L.Minutes(today.MeditationMinutes);

        int scheduled = _state.CustomReminders.Count(r =>
            r.Enabled && r.Kind == ReminderKind.TrafficControl && r.RunsOn(DateTime.Now.DayOfWeek));
        int due = Math.Max(today.TrafficControlDue, scheduled);
        TrafficControlText.Text = due == 0 ? "—" : L.F("chart_tc_of", today.TrafficControlKept, due);
        AmritVelaText.Text = L.T(today.AmritVela ? "chart_av_yes" : "chart_av_no");
        CareText.Text = L.F("chart_care", today.Water, today.EyeRests, today.Stretches);

        BuildWeek();
    }

    private void BuildWeek()
    {
        WeekGrid.Children.Clear();
        WeekGrid.ColumnDefinitions.Clear();

        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var days = Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).ToList();
        double max = Math.Max(10, days.Max(d => _chart.Peek(d)?.MeditationMinutes ?? 0));
        string[] dayKeys = ["day_sun", "day_mon", "day_tue", "day_wed", "day_thu", "day_fri", "day_sat"];

        for (int i = 0; i < days.Count; i++)
        {
            WeekGrid.ColumnDefinitions.Add(new ColumnDefinition());
            DateOnly date = days[i];
            double minutes = _chart.Peek(date)?.MeditationMinutes ?? 0;
            bool isToday = date == today;

            var column = new DockPanel { Margin = new Thickness(6, 0, 6, 0), LastChildFill = true };
            var label = new TextBlock
            {
                Text = L.T(dayKeys[(int)date.DayOfWeek]),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = (Brush)FindResource(isToday ? "AccentDarkBrush" : "InkFaintBrush"),
                FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                Margin = new Thickness(0, 6, 0, 0)
            };
            DockPanel.SetDock(label, Dock.Bottom);
            column.Children.Add(label);

            var track = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = (Brush)FindResource("PeachSoftBrush"),
                ToolTip = L.Minutes(minutes)
            };
            var bar = new Border
            {
                CornerRadius = new CornerRadius(8),
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = (Brush)FindResource(isToday ? "AccentGradient" : "GoldBrush"),
                Opacity = isToday ? 1 : 0.75,
                Height = 0
            };
            track.Child = bar;
            column.Children.Add(track);

            Grid.SetColumn(column, i);
            WeekGrid.Children.Add(column);

            double fraction = minutes <= 0 ? 0 : Math.Max(0.06, minutes / max);
            double target = fraction * 92;
            bar.BeginAnimation(HeightProperty, new DoubleAnimation(0, target, TimeSpan.FromMilliseconds(420 + i * 40))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        int? rating = _ratings.FirstOrDefault(r => r.IsChecked == true)?.Tag as int?;
        _chart.SetCheckIn(rating, NoteBox.Text);

        var show = new DoubleAnimationUsingKeyFrames();
        show.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200))));
        show.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.5))));
        show.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.1))));
        SavedText.BeginAnimation(OpacityProperty, show);
    }

    private void AnimateIn()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Shell.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        ShellScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        ShellScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
