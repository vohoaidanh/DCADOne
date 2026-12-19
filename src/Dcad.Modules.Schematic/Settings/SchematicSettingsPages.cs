// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Commands.Project;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Settings;

/// <summary>
/// S7 DP-G2: the Schematic module's settings pages ST-03 to ST-07 (settings.md), each a <see cref="SettingsForm"/> over
/// <see cref="SchematicSettings"/>. Every value applies at once; *Reset this page* puts its keys back to their defaults.
/// What is project data (pin numbers, wire numbers, wire colours) is edited on the open project, one undo step, and
/// disabled with none open.
/// </summary>
public static class SchematicSettingsPages
{
    public const string CanvasId = "schematic.canvas";
    public const string GridId = "schematic.grid";
    public const string DrawingId = "schematic.drawing";
    public const string WireToolId = "schematic.wiretool";
    public const string PlacementId = "schematic.placement";
    public const string UnitsId = "schematic.units";

    public static IReadOnlyList<ISettingsPage> All { get; } =
    [
        new Page(CanvasId, () => SchematicStrings.SettingsCanvasTitle, Canvas,
            [SchematicSettings.SmoothZoomKey, SchematicSettings.CrosshairKey, SchematicSettings.HoverHighlightKey]),
        new Page(GridId, () => SchematicStrings.SettingsGridTitle, Grid,
            [SchematicSettings.GridLinesKey, SchematicSettings.DefaultGridStepKey, SchematicSettings.SnapPinKey, SchematicSettings.SnapEndpointKey,
             SchematicSettings.SnapSegmentKey, SchematicSettings.SnapRadiusKey]),
        new Page(DrawingId, () => SchematicStrings.SettingsDrawingTitle, Drawing, [SchematicSettings.ShowCrossReferencesKey], SettingsScope.Project),
        new Page(UnitsId, () => SchematicStrings.SettingsUnitsTitle, Units, [], SettingsScope.Project),
        new Page(WireToolId, () => SchematicStrings.SettingsWireToolTitle, WireTool,
            [SchematicSettings.WireContinuousKey, SchematicSettings.WireChainKey, SchematicSettings.SecondWireKey, SchematicSettings.AutoConnectKey,
             SchematicSettings.InsertIntoWireKey]),
        new Page(PlacementId, () => SchematicStrings.SettingsPlacementTitle, Placement,
            [SchematicSettings.RepeatPlacementKey, SchematicSettings.PlaceRemainingKey, SchematicSettings.PropertiesAfterPlacingKey]),
    ];

    /// <summary>The rows of page <paramref name="id"/> for <paramref name="host"/> (tests and the dialog).</summary>
    public static SettingsForm FormOf(string id, IUiHost host) =>
        ((Page)All.Single(p => p.Id == id)).Form(host);

    private static SettingsForm Canvas(IUiHost host, SchematicSettings s) => new(
    [
        new CheckRow(SchematicStrings.SettingSmoothZoom, () => s.SmoothZoom, v => s.SmoothZoom = v),
        new CheckRow(SchematicStrings.SettingCrosshair, () => s.Crosshair, v => s.Crosshair = v),
        new CheckRow(SchematicStrings.SettingHoverHighlight, () => s.HoverHighlight, v => s.HoverHighlight = v),
    ]);

    private static SettingsForm Grid(IUiHost host, SchematicSettings s)
    {
        var steps = SchematicSettings.GridSteps;
        return new(
        [
            new ChoiceRow(SchematicStrings.SettingGridStyle, [SchematicStrings.GridStyleDots, SchematicStrings.GridStyleLines],
                () => s.GridLines ? 1 : 0, i => s.GridLines = i == 1),
            new ChoiceRow(SchematicStrings.SettingDefaultGridStep, [.. steps.Select(mm => mm.ToString("0.#", CultureInfo.InvariantCulture) + " mm")],
                () => Math.Max(0, steps.ToList().IndexOf(s.DefaultGridStepMm)), i => s.DefaultGridStepMm = steps[i]),
            new CheckRow(SchematicStrings.SettingSnapPin, () => s.SnapPin, v => s.SnapPin = v),
            new CheckRow(SchematicStrings.SettingSnapEndpoint, () => s.SnapEndpoint, v => s.SnapEndpoint = v),
            new CheckRow(SchematicStrings.SettingSnapSegment, () => s.SnapSegment, v => s.SnapSegment = v),
            new NumberRow(SchematicStrings.SettingSnapRadius, SchematicSettings.MinSnapRadius, SchematicSettings.MaxSnapRadius, 1,
                () => s.SnapRadiusPx, v => s.SnapRadiusPx = v),
        ]);
    }

    private static SettingsForm Drawing(IUiHost host, SchematicSettings s)
    {
        var open = host.Store is not null;
        CheckRow Project(string label, Func<DrawingSettings, bool> get, Func<DrawingSettings, bool, DrawingSettings> set) => new(
            label,
            () => host.Store?.Current.Settings.Drawing is { } drawing && get(drawing),
            value =>
            {
                if (host.Store is { } store)
                {
                    var settings = store.Current.Settings;
                    store.Execute(new UpdateSettings(settings with { Drawing = set(settings.Drawing, value) }));
                }
            })
        {
            IsEnabled = open,
            Note = open ? null : SchematicStrings.SettingProjectOnly,
        };

        // CR-21: the project's height of each kind of symbol text; a part's or a placed symbol's style goes over it.
        ChoiceRow Height(string kind, string label)
        {
            var builtIn = Dcad.Canvas.Rendering.DrawingStyle.HeightOf(kind);
            string Mm(double mm) => mm.ToString("0.##", CultureInfo.InvariantCulture) + " mm";
            double? Current() => host.Store?.Current.Settings.Drawing.TextStyles.GetValueOrDefault(kind)?.HeightMm;

            // The presets, and a height the project has that is none of them (typed in a file), shown as it is.
            List<double> heights = Current() is { } own && !TextStyle.Heights.Contains(own) ? [.. TextStyle.Heights, own] : [.. TextStyle.Heights];
            return new ChoiceRow(label, [SchematicStrings.Format(SchematicStrings.SettingTextHeightDefault, Mm(builtIn)), .. heights.Select(Mm)],
                () => Current() is { } h ? heights.IndexOf(h) + 1 : 0,
                i =>
                {
                    if (host.Store is not { } store)
                    {
                        return;
                    }

                    var settings = store.Current.Settings;
                    var style = (settings.Drawing.TextStyles.GetValueOrDefault(kind) ?? TextStyle.Empty) with { HeightMm = i == 0 ? null : heights[i - 1] };
                    var styles = style.IsEmpty ? settings.Drawing.TextStyles.Remove(kind) : settings.Drawing.TextStyles.SetItem(kind, style);
                    store.Execute(new UpdateSettings(settings with { Drawing = settings.Drawing with { TextStyles = styles } }));
                })
            {
                IsEnabled = open,
                Note = open ? null : SchematicStrings.SettingProjectOnly,
            };
        }

        return new(
        [
            Project(SchematicStrings.SettingPinNumbers, d => d.ShowPinNumbers, (d, v) => d with { ShowPinNumbers = v }),
            Project(SchematicStrings.SettingWireNumbers, d => d.ShowWireNumbers, (d, v) => d with { ShowWireNumbers = v }),
            Project(SchematicStrings.SettingSignalNames, d => d.ShowSignalNames, (d, v) => d with { ShowSignalNames = v }),
            Project(SchematicStrings.SettingKeepWiresApart, d => d.KeepWiresApart, (d, v) => d with { KeepWiresApart = v }),
            Project(SchematicStrings.SettingWireColours, d => d.ShowWireColours, (d, v) => d with { ShowWireColours = v }),
            new ChoiceRow(SchematicStrings.SettingGroundSymbol, [.. GroundStyle.All.Select(SchematicStrings.GroundStyleName)],
                () => host.Store is { } store ? Math.Max(0, GroundStyle.All.ToList().IndexOf(store.Current.Settings.Drawing.GroundSymbol)) : 0,
                i =>
                {
                    if (host.Store is { } store && store.Current.Settings is var settings && settings.Drawing.GroundSymbol != GroundStyle.All[i])
                    {
                        store.Execute(new UpdateSettings(settings with { Drawing = settings.Drawing with { GroundSymbol = GroundStyle.All[i] } }));
                    }
                })
            {
                IsEnabled = open,
                Note = open ? null : SchematicStrings.SettingProjectOnly,
            },
            Height(TextField.KindTag, SchematicStrings.SettingTagHeight),
            Height(TextField.KindProperty, SchematicStrings.SettingPropertyHeight),
            Height(TextField.KindPinNumber, SchematicStrings.SettingPinNumberHeight),
            Height(TextField.KindPinName, SchematicStrings.SettingPinNameHeight),
            new CheckRow(SchematicStrings.SettingCrossReferences, () => s.ShowCrossReferences, v => s.ShowCrossReferences = v),
            new ButtonRow(SchematicStrings.SettingProjectSettings, () => host.RunCommand("PROJECTPROPERTIES")) { IsEnabled = open },
        ]);
    }

    /// <summary>
    /// CR-24: how the project shows its quantities - wire sizes in mm² or AWG, and each quantity in one unit or the one that reads
    /// best (<see cref="DisplayUnits"/>). Values are stored in base units whatever is chosen, so a change only changes the text.
    /// </summary>
    private static SettingsForm Units(IUiHost host, SchematicSettings s)
    {
        var open = host.Store is not null;
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

        void Change(Func<ProjectSettings, ProjectSettings> change)
        {
            if (host.Store is { } store && change(store.Current.Settings) is var next && next != store.Current.Settings)
            {
                store.Execute(new UpdateSettings(next));
            }
        }

        ChoiceRow Quantity(Quantity quantity)
        {
            var choices = DisplayUnits.Choices(quantity);
            return new ChoiceRow(quantity.NameIn(language), [SchematicStrings.UnitAuto, .. choices],
                () => host.Store?.Current.Settings.Units.GetValueOrDefault(quantity.Id) is { } unit ? choices.ToList().IndexOf(unit) + 1 : 0,
                i => Change(p => p with { Units = i == 0 ? p.Units.Remove(quantity.Id) : p.Units.SetItem(quantity.Id, choices[i - 1]) }))
            {
                IsEnabled = open,
                Note = open ? null : SchematicStrings.SettingProjectOnly,
            };
        }

        return new(
        [
            new ChoiceRow(SchematicStrings.SettingWireSize, ["mm²", "AWG"],
                () => host.Store?.Current.Settings.WireSizeDisplay == WireSizeDisplay.Awg ? 1 : 0,
                i => Change(p => p with { WireSizeDisplay = i == 1 ? WireSizeDisplay.Awg : WireSizeDisplay.Mm2 }))
            {
                IsEnabled = open,
                Note = open ? null : SchematicStrings.SettingProjectOnly,
            },
            .. Quantities.All.Select(Quantity),
            new ButtonRow(SchematicStrings.UnitsUseForNewProjects, () =>
            {
                if (host.Store?.Current.Settings is { } settings)
                {
                    host.NewProjectDefaults = host.NewProjectDefaults with { Units = settings.Units, WireSizeDisplay = settings.WireSizeDisplay };
                }
            })
            {
                IsEnabled = open,
            },
        ]);
    }

    private static SettingsForm WireTool(IUiHost host, SchematicSettings s) => new(
    [
        new CheckRow(SchematicStrings.SettingWireContinuous, () => s.WireContinuous, v => s.WireContinuous = v),
        new CheckRow(SchematicStrings.SettingWireChain, () => s.WireChain, v => s.WireChain = v),
        new ChoiceRow(SchematicStrings.SettingSecondWire, [SchematicStrings.SecondWireAsk, SchematicStrings.SecondWireAllow, SchematicStrings.SecondWireSplice],
            () => (int)s.SecondWire, i => s.SecondWire = (SecondWireMode)i),
        new CheckRow(SchematicStrings.SettingAutoConnect, () => s.AutoConnect, v => s.AutoConnect = v),
        new CheckRow(SchematicStrings.SettingInsertIntoWire, () => s.InsertIntoWire, v => s.InsertIntoWire = v),
    ]);

    private static SettingsForm Placement(IUiHost host, SchematicSettings s) => new(
    [
        new CheckRow(SchematicStrings.SettingRepeatPlacement, () => s.RepeatPlacement, v => s.RepeatPlacement = v),
        new CheckRow(SchematicStrings.SettingPlaceRemaining, () => s.PlaceRemainingSymbols, v => s.PlaceRemainingSymbols = v),
        new CheckRow(SchematicStrings.SettingPropertiesAfterPlacing, () => s.PropertiesAfterPlacing, v => s.PropertiesAfterPlacing = v),
    ]);

    private sealed class Page(string id, Func<string> title, Func<IUiHost, SchematicSettings, SettingsForm> rows, IReadOnlyList<string> keys, SettingsScope scope = SettingsScope.Application) : ISettingsPage
    {
        public string Id => id;

        public string Title => title();

        public SettingsScope Scope => scope;

        public IReadOnlyList<string> SearchTerms(IUiHost host) => [.. Form(host).Rows.Select(r => r.Label)];

        public bool CanReset => true;

        public SettingsForm Form(IUiHost host) => rows(host, SchematicPages.For(host).Settings);

        public object CreateContent(IUiHost host)
        {
            ArgumentNullException.ThrowIfNull(host);
            return new SettingsFormView { DataContext = Form(host) };
        }

        public void Reset(IUiHost host)
        {
            ArgumentNullException.ThrowIfNull(host);
            SchematicPages.For(host).Settings.Reset(keys);
        }
    }
}
