using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace DesktopTCPet;

public partial class EnergyOverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private readonly List<Particle> _particles = [];
    private Point _source;
    private double _phase;
    private double _maxRadius;

    public EnergyOverlayWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => MakeClickThrough();
        CompositionTarget.Rendering += OnRendering;
    }

    public void Start(Point screenSource)
    {
        _source = screenSource;
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        _maxRadius = Math.Sqrt(Width * Width + Height * Height);

        PositionCoreShapes();
        //CreateParticles();
        Show();
    }

    public void Stop()
    {
        Hide();
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
        base.OnClosed(e);
    }

    private void PositionCoreShapes()
    {
        PositionEllipse(AmbientGlow, 420, _source);
        PositionEllipse(BreathHalo, 180, _source);
        PositionEllipse(WaveOne, 120, _source);
        PositionEllipse(WaveTwo, 120, _source);
        PositionEllipse(WaveThree, 120, _source);
    }

    private void CreateParticles()
    {
        Stage.Children.RemoveRange(5, Math.Max(0, Stage.Children.Count - 5));
        _particles.Clear();

        for (int i = 0; i < 46; i++)
        {
            var dot = new Ellipse
            {
                Width = 3 + i % 4,
                Height = 3 + i % 4,
                Fill = new SolidColorBrush(Color.FromArgb(180, 255, (byte)(210 + i % 35), 120)),
                Opacity = 0.0,
                IsHitTestVisible = false
            };
            Stage.Children.Add(dot);
            _particles.Add(new Particle(dot, i * 0.37, 0.35 + (i % 9) * 0.055));
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (!IsVisible)
        {
            return;
        }

        _phase += 0.016;
        AnimateWave(WaveOne, 0.00);
        AnimateWave(WaveTwo, 0.34);
        AnimateWave(WaveThree, 0.68);

        double breath = (Math.Sin(_phase * 1.2) + 1) / 2;
        PositionEllipse(AmbientGlow, 360 + breath * 180, _source);
        AmbientGlow.Opacity = 0.42 + breath * 0.22;
        PositionEllipse(BreathHalo, 130 + breath * 90, _source);
        BreathHalo.Opacity = 0.26 + breath * 0.24;

        foreach (Particle particle in _particles)
        {
            double life = (_phase * particle.Speed + particle.Offset) % 1;
            double angle = particle.Offset * 17.0 + Math.Sin(_phase * 0.4 + particle.Offset) * 0.45;
            double distance = 60 + life * 480;
            double x = _source.X - Left + Math.Cos(angle) * distance;
            double y = _source.Y - Top + Math.Sin(angle) * distance;
            Canvas.SetLeft(particle.Shape, x);
            Canvas.SetTop(particle.Shape, y);
            particle.Shape.Opacity = Math.Sin(life * Math.PI) * 0.55;
        }
    }

    private void AnimateWave(Ellipse wave, double offset)
    {
        double life = (_phase * 0.12 + offset) % 1;
        double radius = 120 + life * _maxRadius * 0.82;
        PositionEllipse(wave, radius, _source);
        wave.Opacity = Math.Sin(life * Math.PI) * 0.38;
    }

    private void PositionEllipse(Ellipse ellipse, double diameter, Point screenSource)
    {
        ellipse.Width = diameter;
        ellipse.Height = diameter;
        Canvas.SetLeft(ellipse, screenSource.X - Left - diameter / 2);
        Canvas.SetTop(ellipse, screenSource.Y - Top - diameter / 2);
    }

    private void MakeClickThrough()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        int style = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, style | WsExTransparent | WsExToolWindow);
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    private sealed record Particle(Ellipse Shape, double Offset, double Speed);
}
