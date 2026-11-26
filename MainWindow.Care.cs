using DesktopTCPet.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;

namespace DesktopTCPet;

/// <summary>
/// Body-care scenes: the pet drinks a glass of water with you, guides a short eye exercise,
/// and stretches along with you. Everything is driven from the main animation loop.
/// </summary>
public partial class MainWindow
{
    private enum Scene
    {
        None,
        WaterOffer,
        Drinking,
        Eyes,
        Stretch,
        Breathe
    }

    private const double PetCenterX = 140;
    private const double PetCenterY = 224;
    private const double DrinkLength = 3.4;
    private const double EyesFarEnd = 20;
    private const double EyesBlinkEnd = 30;
    private const double EyesLength = 36;
    private const double StretchLength = 24;
    private const double BreathLength = 60;
    private const double BreathCycle = 10; // 6 breaths a minute

    private static readonly Geometry DropGeometry = Geometry.Parse("M5,0 C5,0 10,6.5 10,9.5 A5,5 0 0 1 0,9.5 C0,6.5 5,0 5,0 Z");
    private static readonly Geometry StarGeometry = Geometry.Parse("M0,-5 L1.3,-1.3 5,0 1.3,1.3 0,5 -1.3,1.3 -5,0 -1.3,-1.3 Z");
    private static readonly Brush WaterBrush = Frozen(new LinearGradientBrush(Color.FromRgb(0xA8, 0xE0, 0xF8), Color.FromRgb(0x4A, 0x9F, 0xD8), 90));
    private static readonly Brush DropStroke = Frozen(new SolidColorBrush(Color.FromArgb(0xC0, 0x6F, 0xA8, 0xCC)));
    private static readonly Brush SparkBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0xD2, 0x6A)));
    private static readonly List<Point> GlassSamples = BuildGlassSamples();

    private Scene _scene;
    private double _sceneStart;
    private int _sceneStep = -1;
    private readonly HashSet<int> _cues = [];

    // Pose layered on top of the pet's own motion
    private double _poseTilt, _poseLift, _poseSX = 1, _poseSY = 1;
    private Vector? _pupilOverride;
    private double? _blinkOverride;

    // Glass of water
    private double _glassLeft = 204, _glassTop = 249;
    private double _glassTarget, _glassPop, _glassPopVel;
    private double _waterLevel = 0.8;
    private double _slosh;

    // Guiding light
    private Point _starPos;
    private double _starScale = 1, _starOpacity;

    private readonly List<Particle> _particles = [];
    private readonly double[] _sampleProjections = new double[GlassSamples.Count];

    private sealed class Particle
    {
        public required FrameworkElement Shape { get; init; }
        public double X, Y, VX, VY, Gravity, Life, Max, Spin;
    }

    private bool SceneBusy => _scene is Scene.Drinking or Scene.Eyes or Scene.Stretch or Scene.Breathe;

    private double SceneTime => _time - _sceneStart;

    #region Starting scenes

    public void OfferCare(CareKind kind)
    {
        if (_isMeditating || SceneBusy)
        {
            return;
        }

        PauseOffer offer = kind switch
        {
            CareKind.Water => new PauseOffer(Thoughts.Care(kind), L.T("care_water_go"), StartDrinking, 0, 0.22, 10),
            CareKind.Eyes => new PauseOffer(Thoughts.Care(kind), L.T("care_eyes_start"), StartEyeExercise, 0, 0.22, 10),
            _ => new PauseOffer(Thoughts.Care(kind), L.T("care_stretch_go"), StartStretch, 0, 0.22, 10)
        };
        ShowOffer(offer);

        if (kind == CareKind.Water && _offer is not null)
        {
            // A glass pops up beside the pet and it eyes it hopefully.
            BeginScene(Scene.WaterOffer);
            _waterLevel = 0.8;
            _glassTarget = 1;
            SoundFx.Play(Fx.Pop);
        }
    }

    /// <summary>From the menu: do it right now.</summary>
    public void DoCareNow(CareKind kind)
    {
        switch (kind)
        {
            case CareKind.Water:
                StartDrinking();
                break;
            case CareKind.Eyes:
                StartEyeExercise();
                break;
            default:
                StartStretch();
                break;
        }
    }

    private bool PrepareScene(CareKind kind)
    {
        if (_isMeditating)
        {
            return false;
        }

        if (!IsVisible)
        {
            Show();
        }

        ClearOffer();
        _bubbleTimer.Stop();
        _reminders?.ResetCare(kind);
        return true;
    }

    private void StartDrinking()
    {
        bool glassAlreadyOut = _glassPop > 0.3;
        if (!PrepareScene(CareKind.Water))
        {
            return;
        }

        BeginScene(Scene.Drinking);
        if (!glassAlreadyOut)
        {
            _waterLevel = 0.8;
            SoundFx.Play(Fx.Pop);
        }

        _glassTarget = 1;
        SceneText(L.T("care_water_drinking"), progress: false);
    }

    private void StartEyeExercise()
    {
        if (!PrepareScene(CareKind.Eyes))
        {
            return;
        }

        BeginScene(Scene.Eyes);
        _starPos = HeadPoint();
        _starScale = 0.4;
    }

    private void StartStretch()
    {
        if (!PrepareScene(CareKind.Stretch))
        {
            return;
        }

        BeginScene(Scene.Stretch);
    }

    /// <summary>One minute of slow breathing at 6 breaths a minute; the pet breathes with you.</summary>
    public void StartBreathing()
    {
        if (_isMeditating)
        {
            return;
        }

        if (!IsVisible)
        {
            Show();
        }

        ClearOffer();
        _bubbleTimer.Stop();
        BeginScene(Scene.Breathe);
    }

    private void BreatheFrame(double t, ref double lift, ref double sx, ref double sy, ref double rate)
    {
        double c = t % BreathCycle;
        bool inhale = c < BreathCycle / 2;
        double p = inhale ? Smooth(c / (BreathCycle / 2)) : 1 - Smooth((c - BreathCycle / 2) / (BreathCycle / 2));
        rate = 12;
        sx = sy = 1 + 0.12 * p;
        lift = -6 * p;
        _blinkOverride = 0.12;

        int half = (int)(t / (BreathCycle / 2));
        if (half != _sceneStep && t < BreathLength)
        {
            _sceneStep = half;
            SceneText(L.T(inhale ? "breath_in" : "breath_out"), progress: true);
        }

        SetProgress(t / BreathLength);
        if (t >= BreathLength)
        {
            EndScene();
            SoundFx.Play(Fx.Ting);
            Point head = HeadPoint();
            SpawnSparkles(head.X, head.Y + 30, 6, 50);
            Say(L.T("breath_done"), 4);
        }
    }

    private void BeginScene(Scene scene)
    {
        _scene = scene;
        _sceneStart = _time;
        _sceneStep = -1;
        _cues.Clear();
    }

    private void EndScene()
    {
        if (_scene is Scene.Eyes or Scene.Breathe)
        {
            _squashTarget = 0;
        }

        _scene = Scene.None;
        _glassTarget = 0;
        _pupilOverride = null;
        _blinkOverride = null;
    }

    /// <summary>Stop whatever scene is running (double-click, meditation starting, hiding).</summary>
    private void CancelScene()
    {
        if (_scene == Scene.None)
        {
            return;
        }

        bool busy = SceneBusy;
        EndScene();
        if (busy)
        {
            HideBubble();
        }
    }

    private void FinishScene(CareKind kind)
    {
        EndScene();
        CareDone(kind);
    }

    private void CareDone(CareKind kind)
    {
        _reminders?.ResetCare(kind);
        _chart.CareDone(kind);
        _liftVel = -200;
        _squashVel -= 1.2;
        Say(kind switch
        {
            // ~250 ml a glass; EFSA suggests about 2 L of drinks a day (8 glasses).
            CareKind.Water => L.F("care_water_thanks", _chart.Today.Water, (_chart.Today.Water * 0.25).ToString("0.##")),
            CareKind.Eyes => L.T("care_eyes_thanks"),
            _ => L.T("care_stretch_thanks")
        }, kind == CareKind.Water ? 5 : 4);

        if (kind == CareKind.Water)
        {
            ShowDrops(_chart.Today.Water);
        }
    }

    #endregion

    #region Per-frame update

    private void UpdateCare(double dt)
    {
        double t = SceneTime;
        double tilt = 0, lift = 0, sx = 1, sy = 1, rate = 5;
        double starTarget = 0;
        _pupilOverride = null;
        _blinkOverride = null;

        switch (_scene)
        {
            case Scene.WaterOffer:
                // Looking at the glass, with a hopeful little lean.
                _pupilOverride = new Vector(2.5, 1.3);
                tilt = 3;
                break;

            case Scene.Drinking:
                DrinkFrame(t, ref tilt, ref sy);
                break;

            case Scene.Eyes:
                EyesFrame(t, ref starTarget);
                break;

            case Scene.Stretch:
                StretchFrame(t, ref tilt, ref lift, ref sx, ref sy, ref rate);
                break;

            case Scene.Breathe:
                BreatheFrame(t, ref lift, ref sx, ref sy, ref rate);
                break;
        }

        _poseTilt = Ease(_poseTilt, tilt, rate, dt);
        _poseLift = Ease(_poseLift, lift, rate, dt);
        _poseSX = Ease(_poseSX, sx, rate, dt);
        _poseSY = Ease(_poseSY, sy, rate, dt);

        UpdateGlass(dt);

        _starOpacity = Ease(_starOpacity, starTarget, 4, dt);
        GuideStar.Opacity = _starOpacity * (0.85 + 0.15 * Math.Sin(_time * 7));
        GuideStarMove.X = _starPos.X - 11;
        GuideStarMove.Y = _starPos.Y - 11;
        GuideStarScale.ScaleX = GuideStarScale.ScaleY = _starScale;

        UpdateParticles(dt);
    }

    private void DrinkFrame(double t, ref double tilt, ref double sy)
    {
        double s = PetSize.ScaleX;
        var reach = new Vector(PetCenterX + 22 * s - (_glassLeft + 3), PetCenterY + 22 * s - (_glassTop + 3));

        double toMouth = Smooth(t / 0.6);
        double back = Smooth((t - 2.6) / 0.5);
        double p = toMouth * (1 - back);
        GlassMove.X = reach.X * p;
        GlassMove.Y = reach.Y * p;
        GlassTilt.Angle = -58 * p;

        _waterLevel = 0.8 - 0.76 * Smooth((t - 0.6) / 2.0);

        if (t > 0.45 && t < 2.75)
        {
            _blinkOverride = 0.12; // eyes closed, enjoying it
            tilt = 5;
            sy = 1.03;
        }

        double[] gulps = [0.85, 1.45, 2.05];
        for (int i = 0; i < gulps.Length; i++)
        {
            if (t >= gulps[i] && Cue(i))
            {
                SoundFx.Play(Fx.Gulp);
                _squashVel -= 0.9;
                _slosh += 1.4;
            }
        }

        if (t >= 2.8 && Cue(10))
        {
            _glassTarget = 0;
            SoundFx.Play(Fx.Sparkle);
            _liftVel = -230;
            Point head = HeadPoint();
            SpawnDroplets(head.X, head.Y + 10, 9);
            SpawnSparkles(head.X, head.Y + 20, 7, 45);
        }

        if (t >= DrinkLength)
        {
            FinishScene(CareKind.Water);
        }
    }

    // Research notes (see Care research summary):
    //  - 20-20-20: look ~6 m away for ~20 s (Talens-Estarelles et al., 2023, Aston; small benefit).
    //  - Complete "close, squeeze, open" blinks reduce incomplete blinking and dry-eye symptoms (Aston, 2025).
    //  - The circling light is a gentle extra for fun and eye-muscle movement; it is kept short.
    private void EyesFrame(double t, ref double starTarget)
    {
        int step = t < EyesFarEnd ? 0 : t < EyesBlinkEnd ? 1 : 2;
        if (step != _sceneStep)
        {
            _sceneStep = step;
            SoundFx.Play(Fx.Ting);
            SceneText(L.T("eyes_step" + (step + 1)), progress: true);
        }

        SetProgress(t / EyesLength);
        Point eyes = EyePoint();

        switch (step)
        {
            case 0:
            {
                // The light drifts off into the distance; the pet gazes after it.
                double p = Smooth(t / 6);
                Point from = HeadPoint();
                var to = new Point(52, PetCenterY - 92);
                _starPos = new Point(from.X + (to.X - from.X) * p, from.Y + (to.Y - from.Y) * p);
                _starScale = 1 - 0.75 * p;
                starTarget = 1;
                _pupilOverride = new Vector(-2.5, -1.8);
                break;
            }

            case 1:
            {
                // Complete blinks: close… squeeze gently… open, every 2.5 s. The pet scrunches up with you.
                double phase = (t - EyesFarEnd) % 2.5;
                _blinkOverride = phase < 0.4 ? 1 - Math.Sin(Math.PI / 2 * phase / 0.4)
                    : phase < 1.2 ? 0
                    : phase < 1.6 ? Math.Sin(Math.PI / 2 * (phase - 1.2) / 0.4)
                    : 1;
                double squeeze = phase is > 0.4 and < 1.2 ? Math.Sin(Math.PI * (phase - 0.4) / 0.8) : 0;
                _squashTarget = -0.05 * squeeze;
                _pupilOverride = new Vector(0, 0.3);
                break;
            }

            default:
            {
                _squashTarget = 0;
                // The light circles the pet; eyes follow it.
                double angle = -Math.PI / 2 + (t - EyesBlinkEnd) * Math.PI * 2 / 6;
                _starPos = new Point(PetCenterX + Math.Cos(angle) * 104, PetCenterY - 4 + Math.Sin(angle) * 74);
                _starScale = 0.85;
                starTarget = 1;
                Vector toward = _starPos - eyes;
                toward.Normalize();
                _pupilOverride = new Vector(toward.X * 2.6, toward.Y * 2.0);
                break;
            }
        }

        if (t >= EyesLength)
        {
            SpawnSparkles(_starPos.X, _starPos.Y, 10, 14);
            SoundFx.Play(Fx.Sparkle);
            _starOpacity = 0;
            FinishScene(CareKind.Eyes);
        }
    }

    private void StretchFrame(double t, ref double tilt, ref double lift, ref double sx, ref double sy, ref double rate)
    {
        int step = Math.Min(4, (int)(t / 5));
        double local = t - step * 5;
        if (step != _sceneStep)
        {
            _sceneStep = step;
            SoundFx.Play(step < 3 ? Fx.Whoosh : Fx.Ting);
            SceneText(L.T("stretch_step" + (step + 1)), progress: true);
        }

        SetProgress(t / StretchLength);
        rate = 3;

        switch (step)
        {
            case 0: // reach up
                sy = 1.2;
                sx = 0.88;
                lift = -12;
                _pupilOverride = new Vector(0, -2);
                break;

            case 1: // lean left
                tilt = -16;
                sy = 1.08;
                sx = 0.95;
                _pupilOverride = new Vector(-2.5, -0.3);
                break;

            case 2: // lean right
                tilt = 16;
                sy = 1.08;
                sx = 0.95;
                _pupilOverride = new Vector(2.5, -0.3);
                break;

            case 3: // shoulder rolls
            {
                double w = Math.PI * 2 / 2.2;
                rate = 10;
                tilt = 8 * Math.Sin(w * local);
                lift = -5 + 5 * Math.Cos(w * local);
                sy = 1 + 0.04 * Math.Sin(2 * w * local);
                _pupilOverride = new Vector(2 * Math.Sin(w * local), -1.5 * Math.Cos(w * local));
                break;
            }

            default: // shake it out
            {
                rate = 25;
                double wobble = Math.Sin(Math.PI * 2 * 5 * local);
                sx = 1 + 0.07 * wobble;
                sy = 1 - 0.07 * wobble;
                tilt = 4 * Math.Sin(Math.PI * 2 * 3 * local);
                _blinkOverride = 0.3;
                int hop = (int)(local / 0.6);
                if (local < 3.4 && Cue(100 + hop))
                {
                    _liftVel = -140;
                }

                break;
            }
        }

        if (t >= StretchLength)
        {
            Point head = HeadPoint();
            SpawnSparkles(head.X, head.Y + 30, 12, 70);
            SoundFx.Play(Fx.Sparkle);
            FinishScene(CareKind.Stretch);
        }
    }

    private void UpdateGlass(double dt)
    {
        Spring(ref _glassPop, ref _glassPopVel, _glassTarget, 260, 15, dt);
        double pop = Math.Max(0, _glassPop);
        Glass.Opacity = Math.Clamp(pop * 1.6, 0, 1);
        GlassScale.ScaleX = GlassScale.ScaleY = pop;
        if (Glass.Opacity < 0.01)
        {
            if (_glassTarget == 0)
            {
                GlassMove.X = GlassMove.Y = 0;
                GlassTilt.Angle = 0;
            }

            return;
        }

        _slosh = Ease(_slosh, 0, 1.8, dt);
        DrawWater();
    }

    /// <summary>
    /// Draw the water so its surface stays level with the world while the glass tilts,
    /// and keeps its volume: find the line that leaves the right share of the glass below it.
    /// </summary>
    private void DrawWater()
    {
        double angle = GlassTilt.Angle * Math.PI / 180;
        var down = new Vector(Math.Sin(angle), Math.Cos(angle));
        var along = new Vector(down.Y, -down.X);

        for (int i = 0; i < GlassSamples.Count; i++)
        {
            _sampleProjections[i] = GlassSamples[i].X * down.X + GlassSamples[i].Y * down.Y;
        }

        Array.Sort(_sampleProjections);
        double level = Math.Clamp(_waterLevel, 0, 1);
        int index = Math.Clamp((int)((1 - level) * _sampleProjections.Length), 0, _sampleProjections.Length - 1);
        double surface = level <= 0.01 ? _sampleProjections[^1] + 2 : _sampleProjections[index];

        double amp = 0.7 + _slosh;
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            bool first = true;
            for (double s = -45; s <= 45; s += 3)
            {
                double wave = amp * Math.Sin(s * 0.33 + _time * 5.5) + _slosh * 0.6 * Math.Sin(s * 0.12 - _time * 3);
                Point p = (Point)(down * (surface + wave) + along * s);
                if (first)
                {
                    ctx.BeginFigure(p, isFilled: true, isClosed: true);
                    first = false;
                }
                else
                {
                    ctx.LineTo(p, false, false);
                }
            }

            ctx.LineTo((Point)(down * (surface + 90) + along * 45), false, false);
            ctx.LineTo((Point)(down * (surface + 90) - along * 45), false, false);
        }

        geometry.Freeze();
        GlassWater.Data = geometry;

        // Bubbles rising through the water
        Ellipse[] bubbles = [GlassBub1, GlassBub2, GlassBub3];
        for (int i = 0; i < bubbles.Length; i++)
        {
            double speed = _scene == Scene.Drinking ? 26 : 9;
            double rise = (_time * speed * (1 + 0.3 * i) + i * 11) % 34;
            Point p = new Point(10 + 7 * i, 42) - down * rise;
            bool underwater = p.X * down.X + p.Y * down.Y > surface + 1.5 && level > 0.06;
            bubbles[i].Opacity = underwater ? 0.85 : 0;
            Canvas.SetLeft(bubbles[i], p.X - bubbles[i].Width / 2);
            Canvas.SetTop(bubbles[i], p.Y - bubbles[i].Height / 2);
        }
    }

    #endregion

    #region Particles

    private void SpawnDroplets(double x, double y, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var drop = new Path { Data = DropGeometry, Fill = WaterBrush, Width = 10, Height = 15, RenderTransform = new ScaleTransform(0.5, 0.5) };
            double side = i % 2 == 0 ? -1 : 1;
            AddParticle(drop, x - 2.5, y, side * (40 + _random.NextDouble() * 90), -(140 + _random.NextDouble() * 120), 560, 1.0);
        }
    }

    private void SpawnSparkles(double x, double y, int count, double radius)
    {
        for (int i = 0; i < count; i++)
        {
            double angle = _random.NextDouble() * Math.PI * 2;
            double distance = radius * Math.Sqrt(_random.NextDouble());
            var star = new Path { Data = StarGeometry, Fill = SparkBrush, RenderTransform = new ScaleTransform(1, 1) };
            AddParticle(star,
                x + Math.Cos(angle) * distance,
                y + Math.Sin(angle) * distance,
                Math.Cos(angle) * 25,
                -30 - _random.NextDouble() * 40,
                -15,
                0.9 + _random.NextDouble() * 0.6,
                spin: (_random.NextDouble() - 0.5) * 300);
        }
    }

    private void AddParticle(FrameworkElement shape, double x, double y, double vx, double vy, double gravity, double life, double spin = 0)
    {
        shape.IsHitTestVisible = false;
        Particles.Children.Add(shape);
        _particles.Add(new Particle { Shape = shape, X = x, Y = y, VX = vx, VY = vy, Gravity = gravity, Max = life, Spin = spin });
    }

    private void UpdateParticles(double dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            Particle p = _particles[i];
            p.Life += dt;
            if (p.Life >= p.Max)
            {
                Particles.Children.Remove(p.Shape);
                _particles.RemoveAt(i);
                continue;
            }

            p.VY += p.Gravity * dt;
            p.X += p.VX * dt;
            p.Y += p.VY * dt;
            double age = p.Life / p.Max;
            Canvas.SetLeft(p.Shape, p.X);
            Canvas.SetTop(p.Shape, p.Y);
            p.Shape.Opacity = 1 - age * age;
            if (p.Shape.RenderTransform is ScaleTransform scale && p.Spin != 0)
            {
                // Stars twinkle by pulsing in size as they fade.
                double twinkle = (1 - age * 0.6) * (0.8 + 0.2 * Math.Sin(p.Life * 14));
                scale.ScaleX = scale.ScaleY = twinkle;
            }
        }
    }

    #endregion

    #region Bubble helpers

    private void SceneText(string text, bool progress)
    {
        ShowBubble(text, withActions: false);
        _bubbleTimer.Stop();
        if (progress)
        {
            ProgressTrack.Visibility = Visibility.Visible;
        }
    }

    private void SetProgress(double p)
    {
        double width = ProgressTrack.ActualWidth;
        if (width > 0)
        {
            ProgressFill.Width = width * Math.Clamp(p, 0, 1);
        }
    }

    /// <summary>A row of little drops for today's glasses; the newest one pops in.</summary>
    private void ShowDrops(int glasses)
    {
        DropRow.Children.Clear();
        int slots = Math.Clamp(glasses, 8, 12);
        for (int i = 0; i < slots; i++)
        {
            bool filled = i < glasses;
            var drop = new Path
            {
                Data = DropGeometry,
                Width = 10,
                Height = 15,
                Margin = new Thickness(2.5, 0, 2.5, 0),
                Fill = filled ? WaterBrush : System.Windows.Media.Brushes.Transparent,
                Stroke = DropStroke,
                StrokeThickness = filled ? 0 : 1,
                RenderTransformOrigin = new Point(0.5, 0.7)
            };

            if (i == glasses - 1)
            {
                var scale = new ScaleTransform(0, 0);
                drop.RenderTransform = scale;
                var pop = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500))
                {
                    BeginTime = TimeSpan.FromMilliseconds(250),
                    EasingFunction = new BackEase { Amplitude = 0.8, EasingMode = EasingMode.EaseOut }
                };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
            }

            DropRow.Children.Add(drop);
        }

        DropRow.Visibility = Visibility.Visible;
    }

    #endregion

    #region Geometry helpers

    private void PlaceGlass(double petScale)
    {
        _glassLeft = PetCenterX + 146 * petScale / 2 + 2;
        _glassTop = PetCenterY + 178 * petScale / 2 - 50;
        Canvas.SetLeft(Glass, _glassLeft);
        Canvas.SetTop(Glass, _glassTop);
    }

    private Point HeadPoint() => new(PetCenterX, PetCenterY - 62 * PetSize.ScaleX);

    private Point EyePoint() => new(PetCenterX, PetCenterY + 6 * PetSize.ScaleX);

    private bool Cue(int id) => _cues.Add(id);

    private static double Smooth(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static List<Point> BuildGlassSamples()
    {
        var points = new List<Point>();
        for (double y = 1.5; y <= 44.5; y += 1.5)
        {
            double inset = 3.5 * (y - 1) / 43;
            for (double x = 1.5 + inset; x <= 32.5 - inset; x += 1.5)
            {
                points.Add(new Point(x, y));
            }
        }

        return points;
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    #endregion
}
