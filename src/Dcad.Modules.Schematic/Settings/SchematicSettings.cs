// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Settings;

/// <summary>
/// S7 DP-G2: the Schematic module's settings (pages ST-03 … ST-07), kept through <see cref="IUiHost.Settings"/> under
/// <c>schematic.*</c> keys (D-105: a module never writes the shell's settings). Every value applies at once:
/// <see cref="Changed"/> says which key changed and the pages, tools and defaults follow it. A value that cannot be read
/// is its default.
/// </summary>
public sealed class SchematicSettings
{
    public const string SmoothZoomKey = "schematic.smoothZoom";
    public const string CrosshairKey = "schematic.crosshair";
    public const string HoverHighlightKey = "schematic.hoverHighlight";
    public const string GridLinesKey = "schematic.gridLines";
    public const string DefaultGridStepKey = "schematic.defaultGridStepMm";
    public const string SnapPinKey = "schematic.snapPin";
    public const string SnapEndpointKey = "schematic.snapEndpoint";
    public const string SnapSegmentKey = "schematic.snapSegment";
    public const string SnapRadiusKey = "schematic.snapRadiusPx";
    public const string ShowCrossReferencesKey = "schematic.showCrossReferences";
    public const string WireContinuousKey = "schematic.wireContinuous";
    public const string WireChainKey = "schematic.wireChain";
    public const string SecondWireKey = "schematic.secondWire";
    public const string AutoConnectKey = "schematic.autoConnect";
    public const string InsertIntoWireKey = "schematic.insertIntoWire";
    public const string RepeatPlacementKey = "schematic.repeatPlacement";
    public const string PlaceRemainingKey = "schematic.placeRemainingSymbols";
    public const string PropertiesAfterPlacingKey = "schematic.propertiesAfterPlacing";

    public const int MinSnapRadius = 4;
    public const int MaxSnapRadius = 20;

    private readonly IModuleSettings _store;

    public SchematicSettings(IModuleSettings store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>A setting changed (its key).</summary>
    public event EventHandler<string>? Changed;

    /// <summary>The grid steps a new page may start with (ST-04).</summary>
    public static IReadOnlyList<double> GridSteps { get; } = [1, 2.5, 5, 10];

    // ST-03 Canvas
    public bool SmoothZoom { get => Get(SmoothZoomKey, true); set => Set(SmoothZoomKey, value, true); }

    public bool Crosshair { get => Get(CrosshairKey, false); set => Set(CrosshairKey, value, false); }

    public bool HoverHighlight { get => Get(HoverHighlightKey, true); set => Set(HoverHighlightKey, value, true); }

    // ST-04 Grid and snap
    public bool GridLines { get => Get(GridLinesKey, false); set => Set(GridLinesKey, value, false); }

    public double DefaultGridStepMm
    {
        get => Get(DefaultGridStepKey, 2.5) is var step && GridSteps.Contains(step) ? step : 2.5;
        set => Set(DefaultGridStepKey, GridSteps.Contains(value) ? value : 2.5, 2.5);
    }

    public bool SnapPin { get => Get(SnapPinKey, true); set => Set(SnapPinKey, value, true); }

    public bool SnapEndpoint { get => Get(SnapEndpointKey, true); set => Set(SnapEndpointKey, value, true); }

    public bool SnapSegment { get => Get(SnapSegmentKey, true); set => Set(SnapSegmentKey, value, true); }

    public int SnapRadiusPx
    {
        get => Math.Clamp(Get(SnapRadiusKey, 8), MinSnapRadius, MaxSnapRadius);
        set => Set(SnapRadiusKey, Math.Clamp(value, MinSnapRadius, MaxSnapRadius), 8);
    }

    // ST-05 Drawing defaults (the module's own; pin and wire numbers are the project's)
    public bool ShowCrossReferences { get => Get(ShowCrossReferencesKey, true); set => Set(ShowCrossReferencesKey, value, true); }

    // ST-06 Wire tool
    public bool WireContinuous { get => Get(WireContinuousKey, true); set => Set(WireContinuousKey, value, true); }

    public bool WireChain { get => Get(WireChainKey, false); set => Set(WireChainKey, value, false); }

    public SecondWireMode SecondWire { get => Get(SecondWireKey, SecondWireMode.Ask); set => Set(SecondWireKey, value, SecondWireMode.Ask); }

    public bool AutoConnect { get => Get(AutoConnectKey, false); set => Set(AutoConnectKey, value, false); }

    public bool InsertIntoWire { get => Get(InsertIntoWireKey, true); set => Set(InsertIntoWireKey, value, true); }

    // ST-07 Placement
    public bool RepeatPlacement { get => Get(RepeatPlacementKey, true); set => Set(RepeatPlacementKey, value, true); }

    public bool PlaceRemainingSymbols { get => Get(PlaceRemainingKey, true); set => Set(PlaceRemainingKey, value, true); }

    public bool PropertiesAfterPlacing { get => Get(PropertiesAfterPlacingKey, false); set => Set(PropertiesAfterPlacingKey, value, false); }

    /// <summary>Puts <paramref name="keys"/> back to their defaults (Reset this page).</summary>
    public void Reset(IEnumerable<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var key in keys.ToList())
        {
            if (_store.Read(key) is not null)
            {
                _store.Write(key, null);
                Changed?.Invoke(this, key);
            }
        }
    }

    private T Get<T>(string key, T fallback) => _store.Get(key, fallback);

    private void Set<T>(string key, T value, T fallback)
    {
        if (EqualityComparer<T>.Default.Equals(Get(key, fallback), value))
        {
            return;
        }

        // The default is not written: a later version may change a default the user never chose.
        if (EqualityComparer<T>.Default.Equals(value, fallback))
        {
            _store.Write(key, null);
        }
        else
        {
            _store.Set(key, value);
        }

        Changed?.Invoke(this, key);
    }
}
