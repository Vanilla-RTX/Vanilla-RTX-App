using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Vanilla_RTX_App.Core.Overlays;

/// <summary>
/// Drag-to-reorder for a short vertical list, where the row itself is what moves: it lifts off the
/// surface with a border and a shadow, follows the pointer up and down only, the other rows slide
/// out of its way, and it settles back into the surface when let go.
///
/// <para><b>Why this exists beside ListView's own reordering:</b> that one is an OS drag-and-drop,
/// whose image is a system-owned window. It follows the pointer in both directions and out of the
/// app, and none of its look can be changed.</para>
///
/// <para>The rows are children of a plain panel, built by <see cref="Wrap"/>. The panel's children
/// are never reordered here - everything during a drag is Translation over an unchanged layout -
/// so the owner applies the move it is told about and rebuilds, landing every row exactly where it
/// is already standing.</para>
/// </summary>
internal sealed class RowReorder
{
    /// <summary>How far the pointer travels before a press is a drag, so a click never lifts a row.</summary>
    private const double LiftThreshold = 4;

    /// <summary>The lifted row's height. Above the 24-32 the panel's other shadowed controls use, so it reads as over them.</summary>
    private const float LiftedZ = 48;

    private static readonly TimeSpan Slide = TimeSpan.FromMilliseconds(160);

    private readonly Panel _panel;
    private readonly Style _plateStyle;
    private readonly Func<bool> _animationsSuspended;
    private readonly Action<int, int> _moved;
    private Drag? _drag;

    private sealed class Drag
    {
        public required FrameworkElement Row;
        public required Border Plate;
        public required Point Start;
        public Point Pointer;
        public bool Lifted, Settling;

        // Measured at lift. Layout doesn't change during a drag, so these stay true throughout.
        public List<FrameworkElement> Rows = new();
        public double[] Tops = [], Heights = [];
        public int From, To;
    }

    /// <param name="moved">Told (from, to) once a dropped row has settled somewhere new. Never raised for a drag that ends where it began.</param>
    public RowReorder(Panel panel, Style plateStyle, Func<bool> animationsSuspended, Action<int, int> moved)
    {
        (_panel, _plateStyle, _animationsSuspended, _moved) = (panel, plateStyle, animationsSuspended, moved);
        // Scrolling moves the list under a still pointer; the row stays with the pointer.
        _panel.EffectiveViewportChanged += (_, _) => Track();
    }

    /// <summary>
    /// Wraps a row's content in what a drag needs. A mouse can drag it from anywhere its own
    /// controls don't take the press; touch and pen only from <paramref name="gripper"/>, since
    /// anywhere else they are scrolling the panel.
    /// </summary>
    public FrameworkElement Wrap(FrameworkElement content, FrameworkElement gripper)
    {
        var plate = new Border { Style = _plateStyle, Opacity = 0, IsHitTestVisible = false, Shadow = new ThemeShadow() };
        // Transparent rather than unset: a null background isn't hit-tested between the controls.
        var row = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        row.Children.Add(plate);
        row.Children.Add(content);

        // Without this the ScrollViewer takes a touch that starts here as a pan and cancels the pointer.
        gripper.ManipulationMode = ManipulationModes.None;

        row.PointerPressed += (_, e) => Press(row, plate, gripper, e);
        row.PointerMoved += (_, e) =>
        {
            if (_drag is not { Settling: false } drag || drag.Row != row) return;
            drag.Pointer = e.GetCurrentPoint(null).Position;
            Track();
        };
        row.PointerReleased += (_, _) => End(row, keep: true);
        // Also follows every release, by which point End has nothing left to do.
        row.PointerCaptureLost += (_, _) => End(row, keep: false);
        return row;
    }

    private void Press(FrameworkElement row, Border plate, FrameworkElement gripper, PointerRoutedEventArgs e)
    {
        if (_drag is not null) return;
        var point = e.GetCurrentPoint(null);
        if (!point.Properties.IsLeftButtonPressed) return;
        if (point.PointerDeviceType != PointerDeviceType.Mouse
            && e.GetCurrentPoint(gripper).Position.X > gripper.ActualWidth) return;
        if (!row.CapturePointer(e.Pointer)) return;

        // Kept against the window, not the list: the list can scroll during the drag.
        _drag = new Drag { Row = row, Plate = plate, Start = ToPanel(point.Position), Pointer = point.Position };
    }

    private Point ToPanel(Point inWindow) => _panel.TransformToVisual(null).Inverse.TransformPoint(inWindow);

    /// <summary>Puts the row where the pointer is and opens the gap where it would land.</summary>
    private void Track()
    {
        if (_drag is not { Settling: false } drag) return;
        var travel = ToPanel(drag.Pointer).Y - drag.Start.Y;
        if (!drag.Lifted)
        {
            if (Math.Abs(travel) < LiftThreshold) return;
            Lift(drag);
        }

        var (from, height) = (drag.From, drag.Heights[drag.From]);
        var end = drag.Tops[^1] + drag.Heights[^1];
        var top = Math.Clamp(drag.Tops[from] + travel, 0, end - height);
        drag.Row.Translation = new Vector3(0, (float)(top - drag.Tops[from]), 0);

        // A neighbour gives way once the row's leading edge passes its middle.
        double Middle(int i) => drag.Tops[i] + drag.Heights[i] / 2;
        var to = from;
        while (to < drag.Rows.Count - 1 && top + height > Middle(to + 1)) to++;
        while (to > 0 && to <= from && top < Middle(to - 1)) to--;
        if (to == drag.To) return;

        drag.To = to;
        for (var i = 0; i < drag.Rows.Count; i++)
        {
            if (i == from) continue;
            var shift = i > from && i <= to ? -height : i < from && i >= to ? height : 0;
            drag.Rows[i].Translation = new Vector3(0, (float)shift, 0);
        }

        // In a list taller than the panel this scrolls along, one row per step, for as long as the
        // pointer is held past the edge: the scroll moves the list, which lands back in Track.
        drag.Rows[to].StartBringIntoView();
    }

    private void Lift(Drag drag)
    {
        drag.Lifted = true;
        drag.Rows = _panel.Children.OfType<FrameworkElement>().ToList();
        // Layout position, which Translation doesn't affect.
        drag.Tops = drag.Rows.Select(r => (double)r.ActualOffset.Y).ToArray();
        drag.Heights = drag.Rows.Select(r => r.ActualHeight).ToArray();
        drag.From = drag.To = drag.Rows.IndexOf(drag.Row);

        // The lifted row gets no transition: it has to stay on the pointer, not chase it.
        foreach (var row in drag.Rows)
            row.TranslationTransition = row == drag.Row || _animationsSuspended() ? null : new Vector3Transition { Duration = Slide };

        Canvas.SetZIndex(drag.Row, 1);
        drag.Plate.OpacityTransition = _animationsSuspended() ? null : new ScalarTransition { Duration = Slide };
        drag.Plate.Opacity = 1;
        drag.Plate.Translation = new Vector3(0, 0, LiftedZ);
    }

    /// <summary>Lets go. <paramref name="keep"/> false - the pointer was taken away mid-drag - sends the row back where it came from.</summary>
    private async void End(FrameworkElement row, bool keep)
    {
        if (_drag is not { Settling: false } drag || drag.Row != row) return;
        if (!drag.Lifted) { _drag = null; return; }

        drag.Settling = true;
        var (from, to) = (drag.From, keep ? drag.To : drag.From);
        var rest = to > from ? drag.Tops[to] + drag.Heights[to] - drag.Heights[from] : drag.Tops[to];

        if (!_animationsSuspended()) row.TranslationTransition = new Vector3Transition { Duration = Slide };
        row.Translation = new Vector3(0, (float)(rest - drag.Tops[from]), 0);
        if (!keep) foreach (var other in drag.Rows.Where(r => r != row)) other.Translation = Vector3.Zero;
        drag.Plate.Opacity = 0;

        if (!_animationsSuspended()) await Task.Delay(Slide);

        drag.Plate.Translation = Vector3.Zero;
        Canvas.SetZIndex(row, 0);
        _drag = null;

        // The list was rebuilt while the row settled, so these positions are no longer its rows'.
        if (row.Parent != _panel) return;
        if (to != from) _moved(from, to);
    }
}
