using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Vanilla_RTX_App.Core.Overlays;

/// <summary>
/// The settings panel's Advanced section: the content source addresses and every value in
/// <see cref="Tweakables"/>, behind a button that takes three clicks.
///
/// <para><b>The three clicks are the resistance the section is meant to have</b>: nothing in here
/// is needed to use the app, and most of it can make generated packs worse. The count lives for the
/// session - once someone has asked for it they aren't made to ask again until the app restarts.</para>
///
/// <para><b>Rows are built from <see cref="Tweakables.All"/></b>, grouped by section in registry
/// order, so a value added there appears here with no XAML. Each edit writes straight through
/// <see cref="Tweakables.Set"/>, which clamps and saves, so there is nothing to apply. A changed
/// value says so beside its label, and its reset button is live only while it differs.</para>
/// </summary>
public sealed partial class SettingsOverlay
{
    private const int ClicksToRevealAdvanced = 3;
    private static int _advancedClicks;
    private static bool AdvancedRevealed => _advancedClicks >= ClicksToRevealAdvanced;
    private static bool _advancedHidden;

    private bool _suppressTweakableEvents;

    private void ShowAdvancedButton_Click(object sender, RoutedEventArgs e)
    {
        if (AdvancedRevealed)
            _advancedHidden = !_advancedHidden;
        else
            _advancedClicks++;

        ApplyAdvancedState();
    }

    /// <summary>Paints the button's label and the panel for the current reveal state. Called on every open.</summary>
    private void ApplyAdvancedState()
    {
        var remaining = ClicksToRevealAdvanced - _advancedClicks;
        ShowAdvancedButtonText.Text = AdvancedRevealed
            ? (_advancedHidden ? "Show advanced settings" : "Hide advanced settings")
            : remaining == ClicksToRevealAdvanced ? "Show advanced settings"
            : remaining == 1 ? "Click once more to show advanced settings"
            : $"Click {remaining} more times to show advanced settings";

        var visible = AdvancedRevealed && !_advancedHidden;
        AdvancedPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible) BuildTweakableRows();
    }

    private void BuildTweakableRows()
    {
        _suppressTweakableEvents = true;
        try
        {
            TweakableRows.Children.Clear();
            foreach (var group in Tweakables.All.GroupBy(t => t.Section))
            {
                // A rule between groups; the first sits right under the section header.
                if (TweakableRows.Children.Count > 0)
                    TweakableRows.Children.Add(new Border { Style = (Style)Resources["SettingsSeparatorStyle"] });
                var section = new StackPanel { Spacing = 10 };
                section.Children.Add(new TextBlock { Text = group.Key, Style = (Style)Resources["SettingsItemLabelStyle"] });
                foreach (var tweakable in group)
                    section.Children.Add(BuildTweakableRow(tweakable));
                TweakableRows.Children.Add(section);
            }
        }
        finally
        {
            _suppressTweakableEvents = false;
        }
    }

    private Grid BuildTweakableRow(Tweakable tweakable)
    {
        var grid = new Grid { ColumnSpacing = 6 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var changed = new TextBlock
        {
            Text = "changed",
            Style = (Style)Resources["SettingsHintTextStyle"],
            VerticalAlignment = VerticalAlignment.Bottom,
            Visibility = tweakable.IsModified ? Visibility.Visible : Visibility.Collapsed,
        };
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        title.Children.Add(new TextBlock { Text = tweakable.Label, FontSize = 13, TextWrapping = TextWrapping.Wrap, IsTextScaleFactorEnabled = false });
        title.Children.Add(changed);

        // The description is the label's tooltip, like every other setting in the panel. The
        // transparent background lets the whole label area take the hover; the box and the reset
        // button carry tooltips of their own.
        var description = tweakable.Description
            + $" Built-in: {Tweakables.Format(tweakable, tweakable.Default)}."
            + (tweakable.NeedsRestart ? " Takes effect after the app restarts." : "");
        var text = new Grid { VerticalAlignment = VerticalAlignment.Stretch, Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        title.VerticalAlignment = VerticalAlignment.Center;
        text.Children.Add(title);
        ToolTipService.SetToolTip(text, description);
        grid.Children.Add(text);

        var box = new NumberBox
        {
            Minimum = tweakable.Min,
            Maximum = tweakable.Max,
            Value = tweakable.Value,
            SmallChange = tweakable.IsInteger ? 1 : StepFor(tweakable),
            LargeChange = tweakable.IsInteger ? Math.Max(1, Math.Round((tweakable.Max - tweakable.Min) / 10)) : StepFor(tweakable) * 10,
            Width = 112,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
            VerticalAlignment = VerticalAlignment.Center,
            IsTextScaleFactorEnabled = false,
            Translation = new System.Numerics.Vector3(0, 0, 24),
            Shadow = new Microsoft.UI.Xaml.Media.ThemeShadow(),
        };
        ToolTipService.SetToolTip(box, $"{Tweakables.Format(tweakable, tweakable.Min)} to {Tweakables.Format(tweakable, tweakable.Max)}");
        Grid.SetColumn(box, 1);
        grid.Children.Add(box);

        var reset = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 13 },
            Padding = new Thickness(8, 6, 8, 6),
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = tweakable.IsModified,
        };
        if (Application.Current.Resources.TryGetValue("SubtleButtonStyle", out var subtle) && subtle is Style style)
            reset.Style = style;
        ToolTipService.SetToolTip(reset, $"Put back the built-in {Tweakables.Format(tweakable, tweakable.Default)}.");
        Grid.SetColumn(reset, 2);
        grid.Children.Add(reset);

        void Reflect()
        {
            changed.Visibility = tweakable.IsModified ? Visibility.Visible : Visibility.Collapsed;
            reset.IsEnabled = tweakable.IsModified;
        }

        box.ValueChanged += (_, args) =>
        {
            if (_suppressTweakableEvents) return;
            // NaN is what a NumberBox holds while its text is empty; that is no value at all, not zero.
            if (double.IsNaN(args.NewValue)) return;
            Tweakables.Set(tweakable, args.NewValue);
            Reflect();
        };
        reset.Click += (_, _) =>
        {
            Tweakables.Reset(tweakable);
            _suppressTweakableEvents = true;
            box.Value = tweakable.Value;
            _suppressTweakableEvents = false;
            Reflect();
        };

        return grid;
    }

    /// <summary>A spin step that moves a value visibly without taking dozens of clicks across its range.</summary>
    private static double StepFor(Tweakable t)
    {
        var span = t.Max - t.Min;
        return span <= 1 ? 0.01 : span <= 10 ? 0.05 : span <= 50 ? 0.5 : 1;
    }

    private void ResetTweakablesButton_Click(object sender, RoutedEventArgs e)
    {
        Tweakables.ResetAll();
        BuildTweakableRows();
        MainWindow.Log("Every internal value is back to its built-in setting.", MainWindow.LogLevel.Reset);
        _ = _host?.BlinkingLamp(true, true, 0.0);
    }
}
