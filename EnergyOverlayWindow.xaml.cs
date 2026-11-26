using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace DesktopTCPet;

/// <summary>
/// Click-through light that radiates from the point of light across the pet's monitor.
/// Rendering only runs while it is visible, and it fades in and out.
/// </summary>
public partial class EnergyOverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    private readonly List<Particle> _particles = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Random _random = new();
    private Point _source;
    private double _phase;
    private double _lastFrame;
    private double _maxRadius;
    private bool _rendering;
    private int _version;

    public EnergyOverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => MakeClickThrough();
        CreateParticles();
    }

    public void Start(Point screenSource, Rect monitorBounds)
    {
        _version++;
        _source = screenSource;
        Left = monitorBounds.Left;
        Top = monitorBounds.Top;
        Width = monitorBounds.Width;
        Height = monitorBounds.Height;
        _maxRadius = Math.Sqrt(Width * Width + Height * Height);

        if (!IsVisible)
        {
            Opacity = 0;
            _phase = 0;
            Show();
        }

        if (!_rendering)
        {
            _rendering = true;
            _lastFrame = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnRendering;
        }

        BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromSeconds(1.6))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        });
    }

    public void SetSource(Point screenSource) => _source = screenSource;

    public void Stop()
    {
        if (!IsVisible)
        {
            return;
        }

        int version = ++_version;
        var fade = new DoubleAnimation(0, TimeSpan.FromSeconds(1.4))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        fade.Completed += (_, _) =>
        {
            if (version != _version)
            {
                return;
            }

            Hide();
            if (_rendering)
            {
                _rendering = false;
                CompositionTarget.Rendering -= OnRendering;
            }
        };
        BeginAnimation(OpacityProperty, fade);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_rendering)
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        base.OnClosed(e);
    }

    private void CreateParticles()
    {
        for (int i = 0; i < 26; i++)
        {
            double size = 2.5 + _random.NextDouble() * 3;
            var dot = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = new SolidColorBrush(Color.FromArgb(200, 255, (byte)(215 + _random.Next(35)), (byte)(120 + _random.Next(60)))),
                Opacity = 0,
                IsHitTestVisible = false
            };
            Particles.Children.Add(dot);
            _particles.Add(new Particle(dot, _random.NextDouble(), 0.05 + _random.NextDouble() * 0.06, _random.NextDouble() * Math.PI * 2));
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _lastFrame, 0, 0.05);
        _lastFrame = now;
        _phase += dt;

        AnimateWave(WaveOne, 0.00);
        AnimateWave(WaveTwo, 0.34);
        AnimateWave(WaveThree, 0.68);

        // Slow, calm swell (about 10 s), not a breathing rhythm.
        double swell = (Math.Sin(_phase * Math.PI * 2 / 10) + 1) / 2;
        PositionEllipse(AmbientGlow, 380 + swell * 120);
        AmbientGlow.Opacity = 0.45 + swell * 0.15;
        PositionEllipse(BreathHalo, 140 + swell * 40);
        BreathHalo.Opacity = 0.45 + swell * 0.12;

        double shimmer = 1 + Math.Sin(_phase * 2.3) * 0.04;
        PositionEllipse(PointCore, 34 * shimmer);

        foreach (Particle particle in _particles)
        {
            double life = (_phase * particle.Speed + particle.Offset) % 1;
            double angle = particle.Angle + Math.Sin(_phase * 0.25 + particle.Offset * 6) * 0.15;
            double distance = 40 + life * 520;
            Canvas.SetLeft(particle.Shape, _source.X - Left + Math.Cos(angle) * distance);
            Canvas.SetTop(particle.Shape, _source.Y - Top + Math.Sin(angle) * distance);
            particle.Shape.Opacity = Math.Sin(life * Math.PI) * 0.6;
        }
    }

    private void AnimateWave(Ellipse wave, double offset)
    {
        double life = (_phase * 0.07 + offset) % 1;
        double eased = 1 - Math.Pow(1 - life, 2);
        double diameter = 120 + eased * _maxRadius * 0.9;
        PositionEllipse(wave, diameter);
        wave.Opacity = Math.Sin(life * Math.PI) * 0.34;
    }

    private void PositionEllipse(Ellipse ellipse, double diameter)
    {
        ellipse.Width = diameter;
        ellipse.Height = diameter;
        Canvas.SetLeft(ellipse, _source.X - Left - diameter / 2);
        Canvas.SetTop(ellipse, _source.Y - Top - diameter / 2);
    }

    private void MakeClickThrough()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        int style = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, style | WsExTransparent | WsExToolWindow | WsExNoActivate);
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    private sealed record Particle(Ellipse Shape, double Offset, double Speed, double Angle);
}
