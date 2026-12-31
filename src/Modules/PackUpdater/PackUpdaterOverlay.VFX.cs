using System;
using System.Diagnostics;
using System.Numerics;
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
/// Visual effects for the PackUpdater overlay's code-built rows.
///
/// <para>Today that is the winter treatment for the Vanilla RTX: Everwinter row while the app
/// is in its Christmas season: a cold wash and a drifting polar glow behind the full row, with
/// pixel snowflakes falling across it. The row bleeds past the Extras card's inset so the
/// scene spans the card edge to edge while the row's own content stays in line with the column
/// headings.</para>
///
/// <para>The scene is clipped to the row and sits behind its content, so the pack name, status
/// and buttons stay as legible and clickable as every other row. Snow and glow share one timer
/// rather than storyboards, the same bargain as ReactorBackdrop: a permanently running
/// storyboard would recomposite the acrylic window at the display's frame rate, while this
/// repaints at 25 ticks a second and only while the row is in the tree. With
/// SuspendUIAnimations on, the scene holds still: flakes sit scattered over the tinted row and
/// the glow stays put.</para>
/// </summary>
internal static class PackUpdaterOverlayVFX
{
    private const double TickSeconds = 0.04;

    // The horizontal padding of ExtrasPanel's inner StackPanel in PackUpdaterOverlay.xaml.
    // The winter row bleeds this far into it so its scene reaches the card's edges while its
    // content keeps the same inset as every other row.
    private const double ExtrasInset = 20;

    private const int FlakeCount = 28;
    private const int FarFlakeCount = 12;
    private const int MidFlakeCount = 9;

    // The Minecraft snow particle sprites: a diagonal cross, a plus, and a single pixel. Each
    // '#' is one logical pixel; whole-number cell sizes upscale them nearest-neighbor.
    private static readonly string[] DiagonalFlakePattern =
    {
        "#.#",
        ".#.",
        "#.#"
    };

    private static readonly string[] PlusFlakePattern =
    {
        ".#.",
        "###",
        ".#."
    };

    private static readonly string[] PixelFlakePattern = { "#" };

    // Only ever touched on the UI thread, where rows are built and the timer ticks.
    private static readonly Random Desync = new();

    private sealed class Flake
    {
        public required Path Shape { get; init; }
        public required RotateTransform Spin { get; init; }
        public required double Size { get; init; }
        public required double BaseOpacity { get; init; }
        public required double FallSpeed { get; init; }
        public required double DriftSpeed { get; init; }
        public required double SwayAmplitude { get; init; }
        public required double SwayRate { get; init; }
        public required double TwinkleRate { get; init; }
        public required double SpinSpeed { get; init; }
        public required double Phase { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Angle { get; set; }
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
        public required GradientStop WashEnd { get; init; }
        public required SolidColorBrush SnowBrush { get; init; }
        public required Flake[] Flakes { get; init; }
        public readonly Stopwatch Clock = new();
        public DispatcherTimer? Timer { get; set; }
        public bool Subscribed;
        public double Elapsed;
    }

    /// <summary>
    /// Lays the winter scene behind <paramref name="content"/> and returns the full-bleed row
    /// to add to the list. The content keeps its grid; the scene spans the Extras card's full
    /// width while the content keeps the same inset as the other rows.
    /// </summary>
    public static Grid WrapEverwinterRow(Grid content)
    {
        content.Padding = new Thickness(
            content.Padding.Left + ExtrasInset,
            content.Padding.Top,
            content.Padding.Right + ExtrasInset,
            content.Padding.Bottom);

        var snowBrush = new SolidColorBrush(Color.FromArgb(255, 236, 249, 255));

        var wash = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0)
        };
        var washStart = new GradientStop { Offset = 0.0, Color = Color.FromArgb(58, 86, 190, 238) };
        var washMid = new GradientStop { Offset = 0.5, Color = Color.FromArgb(40, 58, 156, 214) };
        var washEnd = new GradientStop { Offset = 1.0, Color = Color.FromArgb(30, 44, 126, 190) };
        wash.GradientStops.Add(washStart);
        wash.GradientStops.Add(washMid);
        wash.GradientStops.Add(washEnd);

        var washLayer = new Border
        {
            Background = wash,
            IsHitTestVisible = false
        };

        var glow = new RadialGradientBrush
        {
            Center = new Point(0.46, 0.48),
            GradientOrigin = new Point(0.40, 0.38),
            RadiusX = 0.42,
            RadiusY = 1.55
        };
        var glowCore = new GradientStop { Offset = 0.0, Color = Color.FromArgb(72, 170, 232, 255) };
        var glowMid = new GradientStop { Offset = 0.55, Color = Color.FromArgb(26, 70, 166, 220) };
        var glowEdge = new GradientStop { Offset = 1.0, Color = Color.FromArgb(0, 70, 166, 220) };
        glow.GradientStops.Add(glowCore);
        glow.GradientStops.Add(glowMid);
        glow.GradientStops.Add(glowEdge);

        var glowLayer = new Border
        {
            Background = glow,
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
            Child = layers,
            IsHitTestVisible = false
        };

        var root = new Grid
        {
            Margin = new Thickness(-ExtrasInset, 0, -ExtrasInset, 0)
        };
        root.Children.Add(frame);
        root.Children.Add(content);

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
            WashEnd = washEnd,
            SnowBrush = snowBrush,
            Flakes = flakes
        };

        snow.SizeChanged += (_, _) => { if (scene.Timer is null) RenderStill(scene); };

        ApplyTheme(scene, ThemeService.Current);
        RenderStill(scene);

        void OnThemeChanged(ElementTheme theme) => ApplyTheme(scene, theme);

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!scene.Subscribed)
            {
                scene.Subscribed = true;
                ThemeService.ThemeChanged += OnThemeChanged;
                ApplyTheme(scene, ThemeService.Current);
            }

            if (!EnvironmentVariables.Persistent.SuspendUIAnimations)
                Start(scene);
            RenderStill(scene);
        }

        void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (scene.Subscribed)
            {
                scene.Subscribed = false;
                ThemeService.ThemeChanged -= OnThemeChanged;
            }
            Stop(scene);
        }

        root.Loaded += OnLoaded;
        root.Unloaded += OnUnloaded;
        return root;
    }

    private static Flake[] BuildFlakes(Canvas snow, SolidColorBrush brush)
    {
        var flakes = new Flake[FlakeCount];

        for (int i = 0; i < FlakeCount; i++)
        {
            var far = i < FarFlakeCount;
            var mid = i < FarFlakeCount + MidFlakeCount;

            int cell = far ? 3 : mid ? 4 : 5;
            var pattern = Desync.Next(10) switch
            {
                < 4 => DiagonalFlakePattern,
                < 8 => PlusFlakePattern,
                _ => PixelFlakePattern
            };
            double size = pattern[0].Length * cell;
            var geometry = BuildFlakeGeometry(pattern);
            var spin = new RotateTransform { CenterX = size / 2, CenterY = size / 2 };
            var opacity = far ? Jitter(0.38, 0.55) : mid ? Jitter(0.62, 0.78) : Jitter(0.84, 0.98);
            var fall = far ? Jitter(0.08, 0.13) : mid ? Jitter(0.15, 0.22) : Jitter(0.24, 0.34);
            var drift = far ? Jitter(-0.003, 0.008) : mid ? Jitter(-0.006, 0.016) : Jitter(-0.010, 0.022);
            var sway = far ? Jitter(0.002, 0.005) : Jitter(0.003, 0.008);

            var shape = new Path
            {
                Data = geometry,
                Fill = brush,
                Width = size,
                Height = size,
                Stretch = Stretch.Fill,
                Opacity = opacity,
                RenderTransform = spin,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };
            snow.Children.Add(shape);

            flakes[i] = new Flake
            {
                Shape = shape,
                Spin = spin,
                Size = size,
                BaseOpacity = opacity,
                FallSpeed = fall,
                DriftSpeed = drift,
                SwayAmplitude = sway,
                SwayRate = Jitter(0.8, 2.0),
                TwinkleRate = Jitter(0.6, 1.7),
                SpinSpeed = Jitter(8, 24) * (Desync.Next(2) == 0 ? 1 : -1),
                Phase = Jitter(0, Math.PI * 2),
                X = Desync.NextDouble(),
                Y = Desync.NextDouble()
            };
        }
        return flakes;
    }

    private static GeometryGroup BuildFlakeGeometry(string[] rows)
    {
        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        for (int row = 0; row < rows.Length; row++)
        {
            int column = 0;
            while (column < rows[row].Length)
            {
                if (rows[row][column] != '#')
                {
                    column++;
                    continue;
                }
                int start = column;
                while (column < rows[row].Length && rows[row][column] == '#') column++;
                group.Children.Add(new RectangleGeometry { Rect = new Rect(start, row, column - start, 1) });
            }
        }
        return group;
    }

    private static double Jitter(double min, double max) => min + Desync.NextDouble() * (max - min);

    private static void ApplyTheme(WinterScene scene, ElementTheme theme)
    {
        if (theme == ElementTheme.Light)
        {
            scene.SnowBrush.Color = Color.FromArgb(255, 46, 128, 176);
            scene.WashStart.Color = Color.FromArgb(84, 118, 188, 232);
            scene.WashMid.Color = Color.FromArgb(62, 132, 200, 238);
            scene.WashEnd.Color = Color.FromArgb(46, 148, 212, 244);
            scene.GlowCore.Color = Color.FromArgb(120, 255, 255, 255);
            scene.GlowMid.Color = Color.FromArgb(40, 225, 245, 255);
            scene.GlowEdge.Color = Color.FromArgb(0, 225, 245, 255);
        }
        else
        {
            scene.SnowBrush.Color = Color.FromArgb(255, 236, 249, 255);
            scene.WashStart.Color = Color.FromArgb(58, 86, 190, 238);
            scene.WashMid.Color = Color.FromArgb(40, 58, 156, 214);
            scene.WashEnd.Color = Color.FromArgb(30, 44, 126, 190);
            scene.GlowCore.Color = Color.FromArgb(72, 170, 232, 255);
            scene.GlowMid.Color = Color.FromArgb(26, 70, 166, 220);
            scene.GlowEdge.Color = Color.FromArgb(0, 70, 166, 220);
        }
    }

    private static void Start(WinterScene scene)
    {
        if (scene.Timer is not null) return;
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
            // The row keeps its tint and last flake positions; a decoration is never worth
            // throwing on every tick.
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
                flake.Shape.Opacity = flake.BaseOpacity;
                flake.Angle = 0;
                flake.Spin.Angle = 0;
                PlaceFlake(scene, flake);
            }
        }

        scene.Glow.Center = new Point(0.46, 0.48);
        scene.Glow.GradientOrigin = new Point(0.40, 0.38);
        scene.Glow.RadiusX = 0.42;
        scene.GlowLayer.Opacity = 0.88;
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

            flake.Angle = (flake.Angle + flake.SpinSpeed * dt) % 360;
            flake.Spin.Angle = flake.Angle;
            flake.Shape.Opacity = flake.BaseOpacity * (0.82 + 0.18 * Math.Sin(t * flake.TwinkleRate + flake.Phase));
            PlaceFlake(scene, flake);
        }

        var centerX = 0.5 + 0.30 * Math.Sin(t * 0.17 + 0.6);
        var centerY = 0.5 + 0.10 * Math.Sin(t * 0.11);
        scene.Glow.Center = new Point(centerX, centerY);
        scene.Glow.GradientOrigin = new Point(centerX - 0.08, centerY - 0.10);
        scene.Glow.RadiusX = 0.40 + 0.05 * Math.Sin(t * 0.08 + 1.2);
        scene.GlowLayer.Opacity = 0.72 + 0.24 * Math.Sin(t * 0.30 + 0.8);
    }

    private static void PlaceFlake(WinterScene scene, Flake flake)
    {
        // Round to whole DIPs so the pixel pattern lands on pixel boundaries.
        double x = Math.Round(flake.X * scene.Snow.ActualWidth - flake.Size / 2);
        double y = Math.Round(flake.Y * scene.Snow.ActualHeight - flake.Size / 2);
        if (flake.Shape.Translation.X != (float)x || flake.Shape.Translation.Y != (float)y)
            flake.Shape.Translation = new Vector3((float)x, (float)y, 0);
    }
}
