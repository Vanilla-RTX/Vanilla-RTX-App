using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Vanilla_RTX_App.Core.Minecraft;
using Vanilla_RTX_App.Modules.Packs;
using Vanilla_RTX_App.Modules.PackUpdater;
using static Vanilla_RTX_App.Core.Settings.EnvironmentVariables;

namespace Vanilla_RTX_App.Core.Settings;

/// <summary>
/// The settings panel's "Activate packs on launch" card - the editor for
/// <see cref="Persistent.PacksToActivate"/> and <see cref="Persistent.ActivatePacksAboveOthers"/>.
/// The work happens in <see cref="PackActivation"/> at launch time; this edits the ordered list and
/// shows it against what is installed.
///
/// <para><b>Each row shows what a launch would actually do.</b> The list is run through
/// <see cref="PackActivation.Resolve"/> on every rebuild, and a row that resolution skips - not
/// installed, or a Vanilla RTX pack below a higher one that is installed - is faded and says why,
/// so the bright rows are exactly the ones the game will get.</para>
///
/// <para><b>The list is one setting for both editions</b>, and each launch resolves it against the
/// edition it starts. So a row reads against the targeted edition's installs - a pack installed
/// only for the other one shows as not installed, and is still activated when that one launches.</para>
///
/// <para>Rows are dragged into order through <see cref="RowReorder"/>; the arrow buttons do the same
/// for the keyboard. Every edit commits immediately and rebuilds every row - a handful of rows, so a
/// rebuild is cheaper than keeping row state in step with reorders.</para>
/// </summary>
public sealed partial class SettingsOverlay
{
    private List<ActivationEntry> _activationEntries = new();
    private List<InstalledPack> _installedPacks = new();
    private RowReorder? _activationReorder;

    // Rows fade to this when a launch wouldn't activate them.
    private const double SkippedRowOpacity = 0.42;

    /// <summary>Re-reads the stored list and what is installed, then rebuilds. Called on every open.</summary>
    private void RefreshActivationList()
    {
        _activationEntries = PackActivation.Parse(Persistent.PacksToActivate).ToList();
        ActivateAboveSwitch.IsOn = Persistent.ActivatePacksAboveOthers;
        try { _installedPacks = PackActivation.FindInstalledPacks(Persistent.IsTargetingPreview); }
        catch { _installedPacks = new(); }
        BuildActivationRows();
    }

    private InstalledPack? Installed(string uuid)
        => _installedPacks.FirstOrDefault(p => p.Uuid.Equals(uuid, StringComparison.OrdinalIgnoreCase));

    /// <summary>A pack's name when it isn't installed here: a base pack's own, an extra's from the cached Extras index, or its UUID.</summary>
    private static string NameOfMissing(string uuid)
        => PackActivation.BasePackName(uuid)
        ?? PackUpdater.ReadCachedIndex(PackUpdater.Extras)?.Find(uuid)?.Name
        ?? uuid;

    private void BuildActivationRows()
    {
        var resolved = PackActivation.Resolve(_activationEntries, _installedPacks);
        var activated = new HashSet<string>(resolved.Select(r => r.Pack.Uuid), StringComparer.OrdinalIgnoreCase);
        var activatedBase = resolved.FirstOrDefault(r => PackActivation.IsBasePack(r.Pack.Uuid)).Pack;

        _subpackComboWidth = WidestSubpackComboWidth();

        _activationReorder ??= new RowReorder(ActivationRows, (Style)Application.Current.Resources["ThemedLiftedRowStyle"],
            () => AnimationsSuspended, MoveActivationRow);

        ActivationRows.Children.Clear();
        for (var i = 0; i < _activationEntries.Count; i++)
            ActivationRows.Children.Add(BuildActivationRow(i, activated, activatedBase));

        ActivationRows.Visibility = _activationEntries.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ActivationEmptyText.Visibility = _activationEntries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>One width for every row's subpack dropdown, so they line up whatever each holds.</summary>
    private double _subpackComboWidth;

    private static List<(string Value, string Label)> SubpackOptions(InstalledPack pack)
    {
        var options = new List<(string Value, string Label)> { (PackActivation.PackDefault, "Pack default") };
        if (PackActivation.HasBasePackSubpacks(pack))
            options.Add((PackActivation.MatchBasePack, "Match base pack"));
        options.AddRange(pack.Subpacks.Select(s => (s.FolderName, s.Name)));
        return options;
    }

    /// <summary>
    /// The width the longest label any listed pack offers needs: its text measured at the
    /// dropdown's font size, plus the box's padding and chevron. Capped, so one pack with a very
    /// long subpack name can't push every row's name into an ellipsis.
    /// </summary>
    private double WidestSubpackComboWidth()
    {
        const double chrome = 56, floor = 150, cap = 260;
        var widest = 0.0;
        foreach (var label in _activationEntries
            .Select(e => Installed(e.Uuid))
            .Where(p => p is { Subpacks.Count: > 0 })
            .SelectMany(p => SubpackOptions(p!).Select(o => o.Label)))
        {
            var probe = new TextBlock { Text = label, FontSize = 14, IsTextScaleFactorEnabled = false };
            probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            widest = Math.Max(widest, probe.DesiredSize.Width);
        }
        return Math.Clamp(Math.Ceiling(widest + chrome), floor, cap);
    }

    private FrameworkElement BuildActivationRow(int index, HashSet<string> activated, InstalledPack? activatedBase)
    {
        var entry = _activationEntries[index];
        var pack = Installed(entry.Uuid);

        var grid = new Grid { ColumnSpacing = 4, MinHeight = 44, Padding = new Thickness(8, 2, 4, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var c = 0; c < 4; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // The Border gives a finger the full height of the row to land on, not just the glyph.
        var gripper = new Border
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Padding = new Thickness(0, 0, 6, 0),
            Child = new FontIcon { Glyph = "", FontSize = 12, Opacity = 0.5, VerticalAlignment = VerticalAlignment.Center },
        };
        ToolTipService.SetToolTip(gripper, "Drag to reorder.");
        grid.Children.Add(gripper);

        string status;
        if (pack is null)
            status = $"Not installed for {MinecraftUserDataLocator.GetVersionDisplayName(Persistent.IsTargetingPreview)}";
        else if (!activated.Contains(pack.Uuid))
            status = $"{pack.VersionDisplay} - skipped, {activatedBase?.Name ?? "a higher Vanilla RTX pack"} is activated instead";
        else
            status = pack.VersionDisplay;

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Opacity = pack is not null && activated.Contains(pack.Uuid) ? 1.0 : SkippedRowOpacity };
        text.Children.Add(new TextBlock
        {
            Text = pack?.Name ?? NameOfMissing(entry.Uuid),
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsTextScaleFactorEnabled = false,
        });
        text.Children.Add(new TextBlock { Text = status, Style = (Style)Resources["SettingsHintTextStyle"] });
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        if (pack is { Subpacks.Count: > 0 })
        {
            var options = SubpackOptions(pack);

            var combo = new ComboBox
            {
                Width = _subpackComboWidth,
                VerticalAlignment = VerticalAlignment.Center,
                Translation = new System.Numerics.Vector3(0, 0, 24),
                Shadow = new Microsoft.UI.Xaml.Media.ThemeShadow(),
                IsTextScaleFactorEnabled = false,
                ItemsSource = options.Select(o => o.Label).ToList(),
                SelectedIndex = Math.Max(0, options.FindIndex(o => o.Value == entry.Subpack)),
            };
            ToolTipService.SetToolTip(combo, "Which subpack to activate. \"Match base pack\" picks the one made for the Vanilla RTX pack activated with it.");
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedIndex < 0) return;
                _activationEntries[index] = entry with { Subpack = options[combo.SelectedIndex].Value };
                CommitActivation(rebuild: false);
            };
            Grid.SetColumn(combo, 2);
            grid.Children.Add(combo);
        }

        AddRowButton(grid, 3, "", "Move up. Higher packs take priority.", index > 0, () => Move(index, -1));
        AddRowButton(grid, 4, "", "Move down.", index < _activationEntries.Count - 1, () => Move(index, +1));
        AddRowButton(grid, 5, "", "Remove from the list. Launching then leaves this pack as the game has it.", true, () =>
        {
            _activationEntries.RemoveAt(index);
            CommitActivation(rebuild: true);
        });

        return _activationReorder!.Wrap(grid, gripper);
    }

    private static void AddRowButton(Grid grid, int column, string glyph, string tooltip, bool enabled, Action onClick)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 12 },
            Padding = new Thickness(8, 6, 8, 6),
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = enabled,
        };
        if (Application.Current.Resources.TryGetValue("SubtleButtonStyle", out var subtle) && subtle is Style style)
            button.Style = style;
        ToolTipService.SetToolTip(button, tooltip);
        button.Click += (_, _) => onClick();
        Grid.SetColumn(button, column);
        grid.Children.Add(button);
    }

    private void Move(int index, int delta)
    {
        var target = index + delta;
        if (target < 0 || target >= _activationEntries.Count) return;
        (_activationEntries[index], _activationEntries[target]) = (_activationEntries[target], _activationEntries[index]);
        CommitActivation(rebuild: true);
    }

    /// <summary>A dragged row landed: it leaves <paramref name="from"/> and everything between closes up behind it.</summary>
    private void MoveActivationRow(int from, int to)
    {
        var entry = _activationEntries[from];
        _activationEntries.RemoveAt(from);
        _activationEntries.Insert(to, entry);
        CommitActivation(rebuild: true);
    }

    private void CommitActivation(bool rebuild)
    {
        Persistent.PacksToActivate = PackActivation.Serialize(_activationEntries);
        if (rebuild) BuildActivationRows();
    }

    private void ActivatePacksSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressCallbacks) return;
        Persistent.ActivatePacksOnLaunch = ActivatePacksSwitch.IsOn;
    }

    private void ActivateAboveSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressCallbacks) return;
        Persistent.ActivatePacksAboveOthers = ActivateAboveSwitch.IsOn;
    }

    /// <summary>
    /// Fills the Add pack menu with every installed pack not already listed - the Vanilla RTX packs
    /// first, then the rest by name - built on open so it always reflects what is installed now.
    /// </summary>
    private void AddActivationPackFlyout_Opening(object sender, object e)
    {
        AddActivationPackFlyout.Items.Clear();

        var candidates = _installedPacks
            .Where(p => !_activationEntries.Any(a => a.Uuid.Equals(p.Uuid, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(p => PackActivation.IsBasePack(p.Uuid) ? 0 : 1)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        if (candidates.Count == 0)
        {
            AddActivationPackFlyout.Items.Add(new MenuFlyoutItem { Text = "Every installed pack is already on the list", IsEnabled = false });
            return;
        }

        foreach (var pack in candidates)
        {
            var item = new MenuFlyoutItem { Text = $"{pack.Name}  ({pack.VersionDisplay})" };
            item.Click += (_, _) =>
            {
                var subpack = PackActivation.HasBasePackSubpacks(pack) ? PackActivation.MatchBasePack : PackActivation.PackDefault;
                // On top: the newest addition is usually the one the user wants to win.
                _activationEntries.Insert(0, new ActivationEntry(pack.Uuid, subpack));
                CommitActivation(rebuild: true);
            };
            AddActivationPackFlyout.Items.Add(item);
        }
    }

    private void ResetActivationPacksButton_Click(object sender, RoutedEventArgs e)
    {
        _activationEntries = PackActivation.DefaultEntries.ToList();
        CommitActivation(rebuild: true);
        MainWindow.Log("Packs to activate on launch restored to defaults: Vanilla RTX, then Normals, then Opus - whichever is installed first.", MainWindow.LogLevel.Reset);
        _ = _host?.BlinkingLamp(true, true, 0.0);
    }
}
