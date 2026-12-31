using System;
using System.Diagnostics;
using System.Numerics;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Vanilla_RTX_App.Core.Settings;
using Vanilla_RTX_App.Core.Shell;
using Windows.Foundation;
using Windows.UI;

namespace Vanilla_RTX_App.Modules.PackUpdater;

/// <summary>
/// The winter treatment for the Vanilla RTX: Everwinter row while the app is in its Christmas
/// season: a cold glow drifting behind the row, snow falling across its full width, and a
/// "Winter Special" chip beside the pack name that glints now and then.
///
/// <para>Everything is clipped to the row and sits behind its content, so the pack name,
/// status and buttons stay as legible and clickable as every other row. Snow, glow and chip
/// glint share one timer rather than storyboards, the same bargain as ReactorBackdrop: a
/// permanently running storyboard would recomposite the acrylic window at the display's frame
/// rate, while this repaints at 25 ticks a second and only while the row is in the tree. With
/// SuspendUIAnimations on, the scene holds still: flakes sit scattered over the tinted row and
/// the glow stays put.</para>
/// </summary>
internal static class EverwinterRowVFX
{
    private const double TickSeconds = 0.04;
    private const double CornerRadius = 6;
    private const int FlakeCount = 34;
    private const int FarFlakeCount = 14;
    private const int MidFlakeCount = 12;
    private const double GlintWidth = 36;

    // Only ever touched on the UI thread, where rows are built and the timer ticks.
    private static readonly Random Desync = new();

    internal sealed class BadgeVFX
    {
        public required Border Root { get; init; }
        public required FrameworkElement Glint { get; init; }
    }

    private sealed class Flake
    {
        public required Ellipse Shape { get; init; }
        public required double Radius { get; init; }
        public required double BaseOpacity { get; init; }
        public required double FallSpeed { get; init; }
        public required double DriftSpeed { get; init; }
        public required double SwayAmplitude { get; init; }
        public required double SwayRate { get; init; }
        public required double TwinkleRate { get; init; }
        public required double Phase { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
    }

    private sealed class WinterScene
    {
        public required Canvas Snow { get; init; }
        public required Border GlowLayer { get; init; }
        public required RadialGradientBrush Glow { get; init; }
        public required GradientStop GlowCore { get; init; }
        public required GradientStop GlowMid { get; init; }
        public required GradientStop GlowEdge { get; init; }
        public required GradientStop WashStart { get; init; }
        public required GradientStop WashMid { get; init; }
        public required SolidColorBrush SnowBrush { get; init; }
        public required Flake[] Flakes { get; init; }
        public required BadgeVFX Badge { get; init; }
        public required double GlintDelay { get; init; }
        public required double GlintPass { get; init; }
        public required double GlintPeriod { get; init; }
        public readonly Stopwatch Clock = new();
        public DispatcherTimer? Timer { get; set; }
        public double Elapsed;
    }

    /// <summary>
    /// The "Winter Special" chip that goes beside the pack name. Returned together with its
    /// glint so <see cref="Wrap"/> can sweep the glint from the row's timer.
    /// </summary>
    public static BadgeVFX CreateBadge()
    {
        var white = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));

        var fill = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        fill.GradientStops.Add(new GradientStop { Offset = 0.0, Color = Color.FromArgb(255, 18, 84, 124) });
        fill.GradientStops.Add(new GradientStop { Offset = 0.55, Color = Color.FromArgb(255, 28, 112, 156) });
        fill.GradientStops.Add(new GradientStop { Offset = 1.0, Color = Color.FromArgb(255, 44, 142, 190) });

        var content = new Grid
        {
            Padding = new Thickness(7, 3, 9, 3),
            ColumnSpacing = 5
        };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        content.Children.Add(BuildSnowflakeIcon(white));
        var label = new TextBlock
        {
            Text = "Winter Special",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = white,
            VerticalAlignment = VerticalAlignment.Center,
            IsTextScaleFactorEnabled = false
        };
        Grid.SetColumn(label, 1);
        content.Children.Add(label);

        var glintBrush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        glintBrush.GradientStops.Add(new GradientStop { Offset = 0.0, Color = Color.FromArgb(165, 255, 255, 255) });
        glintBrush.GradientStops.Add(new GradientStop { Offset = 0.55, Color = Color.FromArgb(70, 255, 255, 255) });
        glintBrush.GradientStops.Add(new GradientStop { Offset = 1.0, Color = Color.FromArgb(0, 255, 255, 255) });

        var glint = new Ellipse
        {
            Width = GlintWidth,
            Height = 30,
            Fill = glintBrush,
            Opacity = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Translation = new Vector3((float)-GlintWidth, 0, 0),
            IsHitTestVisible = false
        };

        var host = new Grid();
        host.Children.Add(glint);
        host.Children.Add(content);

        var clip = new RectangleGeometry();
        host.Clip = clip;
        host.SizeChanged += (_, _) => clip.Rect = new Rect(0, 0, host.ActualWidth, host.ActualHeight);

        var badge = new Border
        {
            CornerRadius = new CornerRadius(4),
            Background = fill,
            Child = host,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTipService.SetToolTip(badge, "The winter seasonal pack, featured for the holidays.");

        return new BadgeVFX { Root = badge, Glint = glint };
    }

    /// <summary>
    /// Lays the winter scene behind <paramref name="content"/> and returns the row to add to the
    /// list. The content keeps its own grid and padding; the scene stretches across the whole row.
    /// </summary>
    public static Grid Wrap(Grid content, BadgeVFX badge)
    {
        var snowBrush = new SolidColorBrush(Color.FromArgb(255, 236, 249, 255));

        var wash = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0)
        };
        var washStart = new GradientStop { Offset = 0.0, Color = Color.FromArgb(48, 91, 193, 234) };
        var washMid = new GradientStop { Offset = 0.45, Color = Color.FromArgb(22, 50, 132, 184) };
        var washEnd = new GradientStop { Offset = 1.0, Color = Color.FromArgb(0, 50, 132, 184) };
        wash.GradientStops.Add(washStart);
        wash.GradientStops.Add(washMid);
        wash.GradientStops.Add(washEnd);

        var washLayer = new Border
        {
            Background = wash,
            CornerRadius = new CornerRadius(CornerRadius),
            IsHitTestVisible = false
        };

        var glow = new RadialGradientBrush
        {
            Center = new Point(0.46, 0.48),
            GradientOrigin = new Point(0.40, 0.38),
            RadiusX = 0.42,
            RadiusY = 1.55
        };
        var glowCore = new GradientStop { Offset = 0.0, Color = Color.FromArgb(64, 164, 230, 255) };
        var glowMid = new GradientStop { Offset = 0.55, Color = Color.FromArgb(24, 62, 158, 214) };
        var glowEdge = new GradientStop { Offset = 1.0, Color = Color.FromArgb(0, 62, 158, 214) };
        glow.GradientStops.Add(glowCore);
        glow.GradientStops.Add(glowMid);
        glow.GradientStops.Add(glowEdge);

        var glowLayer = new Border
        {
            Background = glow,
            CornerRadius = new CornerRadius(CornerRadius),
            Opacity = 0.88,
            IsHitTestVisible = false
        };

        var snow = new Canvas
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsHitTestVisible = false
        };
        var snowClip = new RectangleGeometry();
        snow.Clip = snowClip;
        snow.SizeChanged += (_, _) => snowClip.Rect = new Rect(0, 0, snow.ActualWidth, snow.ActualHeight);

        var flakes = BuildFlakes(snow, snowBrush);

        var layers = new Grid();
        layers.Children.Add(washLayer);
        layers.Children.Add(glowLayer);
        layers.Children.Add(snow);

        var frame = new Border
        {
            CornerRadius = new CornerRadius(CornerRadius),
            Child = layers,
            IsHitTestVisible = false
        };

        var root = new Grid();
        root.Children.Add(frame);
        root.Children.Add(content);

        var glintPass = Jitter(0.75, 1.10);
        var scene = new WinterScene
        {
            Snow = snow,
            GlowLayer = glowLayer,
            Glow = glow,
            GlowCore = glowCore,
            GlowMid = glowMid,
            GlowEdge = glowEdge,
            WashStart = washStart,
            WashMid = washMid,
            SnowBrush = snowBrush,
            Flakes = flakes,
            Badge = badge,
            GlintDelay = Jitter(0.7, 4.2),
            GlintPass = glintPass,
            GlintPeriod = glintPass + Jitter(3.5, 6.5)
        };

        snow.SizeChanged += (_, _) => { if (scene.Timer is null) RenderStill(scene); };

        ApplyTheme(scene, ThemeService.Current);
        RenderStill(scene);

        void OnThemeChanged(ElementTheme theme) => ApplyTheme(scene, theme);

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            root.Loaded -= OnLoaded;
            root.Unloaded += OnUnloaded;
            ThemeService.ThemeChanged += OnThemeChanged;
            ApplyTheme(scene, ThemeService.Current);

            if (!EnvironmentVariables.Persistent.SuspendUIAnimations)
                Start(scene);
            RenderStill(scene);
        }

        void OnUnloaded(object sender, RoutedEventArgs e)
        {
            root.Unloaded -= OnUnloaded;
            ThemeService.ThemeChanged -= OnThemeChanged;
            Stop(scene);
        }

        root.Loaded += OnLoaded;
        return root;
    }

    private static Canvas BuildSnowflakeIcon(SolidColorBrush stroke)
    {
        var icon = new Canvas
        {
            Width = 12,
            Height = 12,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        void AddArm(double x1, double y1, double x2, double y2)
        {
            icon.Children.Add(new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = stroke,
                StrokeThickness = 1.15,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        // Three diameters through the centre make six arms.
        AddArm(6, 1, 6, 11);
        AddArm(1.67, 3.5, 10.33, 8.5);
        AddArm(1.67, 8.5, 10.33, 3.5);
        return icon;
    }

    private static Flake[] BuildFlakes(Canvas snow, SolidColorBrush brush)
    {
        var flakes = new Flake[FlakeCount];
        for (int i = 0; i < FlakeCount; i++)
        {
            var far = i < FarFlakeCount;
            var mid = i < FarFlakeCount + MidFlakeCount;

            var radius = far ? Jitter(0.9, 1.4) : mid ? Jitter(1.5, 2.2) : Jitter(2.3, 3.3);
            var opacity = far ? Jitter(0.30, 0.52) : mid ? Jitter(0.55, 0.76) : Jitter(0.78, 0.96);
            var fall = far ? Jitter(0.12, 0.20) : mid ? Jitter(0.22, 0.36) : Jitter(0.34, 0.54);
            var drift = far ? Jitter(-0.004, 0.012) : mid ? Jitter(-0.008, 0.020) : Jitter(-0.012, 0.028);
            var sway = Jitter(0.003, 0.010);

            var shape = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Fill = brush,
                Opacity = opacity,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(shape, 0);
            Canvas.SetTop(shape, 0);
            snow.Children.Add(shape);

            flakes[i] = new Flake
            {
                Shape = shape,
                Radius = radius,
                BaseOpacity = opacity,
                FallSpeed = fall,
                DriftSpeed = drift,
                SwayAmplitude = sway,
                SwayRate = Jitter(0.9, 2.3),
                TwinkleRate = Jitter(0.6, 1.9),
                Phase = Jitter(0, Math.PI * 2),
                X = Desync.NextDouble(),
                Y = Desync.NextDouble()
            };
        }
        return flakes;
    }

    private static double Jitter(double min, double max) => min + Desync.NextDouble() * (max - min);

    private static void ApplyTheme(WinterScene scene, ElementTheme theme)
    {
        if (theme == ElementTheme.Light)
        {
            scene.SnowBrush.Color = Color.FromArgb(255, 70, 150, 196);
            scene.WashStart.Color = Color.FromArgb(40, 64, 151, 200);
            scene.WashMid.Color = Color.FromArgb(18, 64, 151, 200);
            scene.GlowCore.Color = Color.FromArgb(52, 86, 178, 224);
            scene.GlowMid.Color = Color.FromArgb(22, 86, 178, 224);
            scene.GlowEdge.Color = Color.FromArgb(0, 86, 178, 224);
        }
        else
        {
            scene.SnowBrush.Color = Color.FromArgb(255, 236, 249, 255);
            scene.WashStart.Color = Color.FromArgb(48, 91, 193, 234);
            scene.WashMid.Color = Color.FromArgb(22, 50, 132, 184);
            scene.GlowCore.Color = Color.FromArgb(64, 164, 230, 255);
            scene.GlowMid.Color = Color.FromArgb(24, 62, 158, 214);
            scene.GlowEdge.Color = Color.FromArgb(0, 62, 158, 214);
        }
    }

    private static void Start(WinterScene scene)
    {
        scene.Clock.Restart();
        scene.Elapsed = 0;
        scene.Timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(TickSeconds) };
        scene.Timer.Tick += (_, _) => Tick(scene);
        scene.Timer.Start();
    }

    private static void Stop(WinterScene scene)
    {
        scene.Timer?.Stop();
        scene.Timer = null;
    }

    private static void Tick(WinterScene scene)
    {
        try
        {
            var now = scene.Clock.Elapsed.TotalSeconds;
            var dt = Math.Clamp(now - scene.Elapsed, 0, 0.12);
            scene.Elapsed = now;
            Advance(scene, dt, now);
        }
        catch (Exception ex)
        {
            // The row keeps its tint, badge and last flake positions; a decoration is never
            // worth throwing on every tick.
            Trace.WriteLine($"[PackUpdater] Everwinter VFX stopped: {ex.Message}");
            Stop(scene);
        }
    }

    private static void RenderStill(WinterScene scene)
    {
        var width = scene.Snow.ActualWidth;
        var height = scene.Snow.ActualHeight;
        if (width > 0 && height > 0)
        {
            foreach (var flake in scene.Flakes)
            {
                Canvas.SetLeft(flake.Shape, flake.X * width - flake.Radius);
                Canvas.SetTop(flake.Shape, flake.Y * height - flake.Radius);
                flake.Shape.Opacity = flake.BaseOpacity;
            }
        }

        scene.Glow.Center = new Point(0.46, 0.48);
        scene.Glow.GradientOrigin = new Point(0.40, 0.38);
        scene.Glow.RadiusX = 0.42;
        scene.GlowLayer.Opacity = 0.88;
        scene.Badge.Glint.Opacity = 0;
        scene.Badge.Glint.Translation = new Vector3((float)-GlintWidth, 0, 0);
    }

    private static void Advance(WinterScene scene, double dt, double t)
    {
        var width = scene.Snow.ActualWidth;
        var height = scene.Snow.ActualHeight;
        if (width <= 0 || height <= 0) return;

        foreach (var flake in scene.Flakes)
        {
            flake.X += (flake.DriftSpeed + flake.SwayAmplitude * Math.Sin(t * flake.SwayRate + flake.Phase)) * dt;
            flake.Y += flake.FallSpeed * dt;
            if (flake.Y > 1.08)
            {
                flake.Y = -0.08;
                flake.X = Desync.NextDouble();
            }
            if (flake.X > 1.04) flake.X -= 1.08;
            else if (flake.X < -0.04) flake.X += 1.08;

            Canvas.SetLeft(flake.Shape, flake.X * width - flake.Radius);
            Canvas.SetTop(flake.Shape, flake.Y * height - flake.Radius);
            flake.Shape.Opacity = flake.BaseOpacity * (0.82 + 0.18 * Math.Sin(t * flake.TwinkleRate + flake.Phase));
        }

        var centerX = 0.5 + 0.30 * Math.Sin(t * 0.17 + 0.6);
        var centerY = 0.5 + 0.10 * Math.Sin(t * 0.11);
        scene.Glow.Center = new Point(centerX, centerY);
        scene.Glow.GradientOrigin = new Point(centerX - 0.08, centerY - 0.10);
        scene.Glow.RadiusX = 0.40 + 0.05 * Math.Sin(t * 0.08 + 1.2);
        scene.GlowLayer.Opacity = 0.72 + 0.24 * Math.Sin(t * 0.30 + 0.8);

        UpdateBadgeGlint(scene, t);
    }

    private static void UpdateBadgeGlint(WinterScene scene, double t)
    {
        var glint = scene.Badge.Glint;
        if (t < scene.GlintDelay)
        {
            SetGlint(glint, 0, -GlintWidth);
            return;
        }

        var phase = (t - scene.GlintDelay) % scene.GlintPeriod;
        if (phase > scene.GlintPass)
        {
            SetGlint(glint, 0, -GlintWidth);
            return;
        }

        var progress = phase / scene.GlintPass;
        var travel = scene.Badge.Root.ActualWidth + GlintWidth;
        SetGlint(glint, 1, -GlintWidth + travel * progress);
    }

    private static void SetGlint(FrameworkElement glint, double opacity, double x)
    {
        if (glint.Opacity != opacity) glint.Opacity = opacity;
        if (glint.Translation.X != (float)x) glint.Translation = new Vector3((float)x, 0, 0);
    }
}
