using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Vanilla_RTX_App.Core.Overlays;

/// <summary>
/// The settings panel's Advanced section: the content source addresses and every value in
/// <see cref="InternalValues"/>, behind a button that takes three clicks.
///
/// <para><b>The three clicks are the resistance the section is meant to have</b>: nothing in here
/// is needed to use the app, and most of it can make generated packs worse. The count lives for the
/// session - once someone has asked for it they aren't made to ask again until the app restarts.</para>
///
/// <para><b>Rows are built from <see cref="InternalValues.All"/></b>, grouped by section in registry
/// order, so a value added there appears here with no XAML. Each edit writes straight through
/// <see cref="InternalValues.Set"/>, which clamps and saves, so there is nothing to apply. A changed
/// value says so beside its label, and its reset button is live only while it differs.</para>
/// </summary>
public sealed partial class SettingsOverlay
{
    private const int ClicksToRevealAdvanced = 3;
    private static int _advancedClicks;
    private static bool AdvancedRevealed => _advancedClicks >= ClicksToRevealAdvanced;
    private static bool _advancedHidden;

    private bool _suppressInternalValueEvents;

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
        if (visible) BuildInternalValueRows();
    }

    private void BuildInternalValueRows()
    {
        _suppressInternalValueEvents = true;
        try
        {
            InternalValueRows.Children.Clear();
            foreach (var group in InternalValues.All.GroupBy(t => t.Section))
            {
                // A rule between groups; the first sits right under the section header.
                if (InternalValueRows.Children.Count > 0)
                    InternalValueRows.Children.Add(new Border { Style = (Style)Resources["SettingsSeparatorStyle"] });
                var section = new StackPanel { Spacing = 10 };
                section.Children.Add(new TextBlock { Text = group.Key, Style = (Style)Resources["SettingsItemLabelStyle"] });
                foreach (var internalValue in group)
                    section.Children.Add(BuildInternalValueRow(internalValue));
                InternalValueRows.Children.Add(section);
            }
        }
        finally
        {
            _suppressInternalValueEvents = false;
        }
    }

    private Grid BuildInternalValueRow(InternalValue internalValue)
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
            Visibility = internalValue.IsModified ? Visibility.Visible : Visibility.Collapsed,
        };
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        title.Children.Add(new TextBlock { Text = internalValue.Label, FontSize = 13, TextWrapping = TextWrapping.Wrap, IsTextScaleFactorEnabled = false });
        title.Children.Add(changed);

        // The description is the label's tooltip, like every other setting in the panel. The
        // transparent background lets the whole label area take the hover; the box and the reset
        // button carry tooltips of their own.
        var description = internalValue.Description
            + $" Built-in: {InternalValues.Format(internalValue, internalValue.Default)}."
            + (internalValue.NeedsRestart ? " Takes effect after the app restarts." : "");
        var text = new Grid { VerticalAlignment = VerticalAlignment.Stretch, Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        title.VerticalAlignment = VerticalAlignment.Center;
        text.Children.Add(title);
        ToolTipService.SetToolTip(text, description);
        grid.Children.Add(text);

        var box = new NumberBox
        {
            Minimum = internalValue.Min,
            Maximum = internalValue.Max,
            Value = internalValue.Value,
            SmallChange = internalValue.IsInteger ? 1 : StepFor(internalValue),
            LargeChange = internalValue.IsInteger ? Math.Max(1, Math.Round((internalValue.Max - internalValue.Min) / 10)) : StepFor(internalValue) * 10,
            Width = 112,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
            VerticalAlignment = VerticalAlignment.Center,
            IsTextScaleFactorEnabled = false,
            Translation = new System.Numerics.Vector3(0, 0, 24),
            Shadow = new Microsoft.UI.Xaml.Media.ThemeShadow(),
        };
        ToolTipService.SetToolTip(box, $"{InternalValues.Format(internalValue, internalValue.Min)} to {InternalValues.Format(internalValue, internalValue.Max)}");
        Grid.SetColumn(box, 1);
        grid.Children.Add(box);

        var reset = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 13 },
            Padding = new Thickness(8, 6, 8, 6),
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = internalValue.IsModified,
        };
        if (Application.Current.Resources.TryGetValue("SubtleButtonStyle", out var subtle) && subtle is Style style)
            reset.Style = style;
        ToolTipService.SetToolTip(reset, $"Put back the built-in {InternalValues.Format(internalValue, internalValue.Default)}.");
        Grid.SetColumn(reset, 2);
        grid.Children.Add(reset);

        void Reflect()
        {
            changed.Visibility = internalValue.IsModified ? Visibility.Visible : Visibility.Collapsed;
            reset.IsEnabled = internalValue.IsModified;
        }

        box.ValueChanged += (_, args) =>
        {
            if (_suppressInternalValueEvents) return;
            // NaN is what a NumberBox holds while its text is empty; that is no value at all, not zero.
            if (double.IsNaN(args.NewValue)) return;
            InternalValues.Set(internalValue, args.NewValue);
            Reflect();
        };
        reset.Click += (_, _) =>
        {
            InternalValues.Reset(internalValue);
            _suppressInternalValueEvents = true;
            box.Value = internalValue.Value;
            _suppressInternalValueEvents = false;
            Reflect();
        };

        return grid;
    }

    /// <summary>A spin step that moves a value visibly without taking dozens of clicks across its range.</summary>
    private static double StepFor(InternalValue t)
    {
        var span = t.Max - t.Min;
        return span <= 1 ? 0.01 : span <= 10 ? 0.05 : span <= 50 ? 0.5 : 1;
    }

    private void ResetInternalValuesButton_Click(object sender, RoutedEventArgs e)
    {
        InternalValues.ResetAll();
        BuildInternalValueRows();
        MainWindow.Log("Every internal value is back to its built-in setting.", MainWindow.LogLevel.Reset);
        _ = _host?.BlinkingLamp(true, true, 0.0);
    }
}
