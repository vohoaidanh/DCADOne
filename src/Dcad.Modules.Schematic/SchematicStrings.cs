// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Modules.Schematic;

/// <summary>The module's own UI strings: <c>Resources/SchematicStrings.resx</c> (en) and its vi satellite. Read with
/// <see cref="CultureInfo.CurrentUICulture"/>, like the App's strings.</summary>
public static class SchematicStrings
{
    private static readonly ResourceManager Resources = new("Dcad.Modules.Schematic.Resources.SchematicStrings", typeof(SchematicStrings).Assembly);

    /// <summary>Workspace selector (SH-04).</summary>
    public static string WorkspaceTitle => Get(nameof(WorkspaceTitle));

    /// <summary>The Wires table (SC-DOC-03): tab title and column headers.</summary>
    public static string WiresTitle => Get(nameof(WiresTitle));

    public static string WireNumber => Get(nameof(WireNumber));

    public static string WireFrom => Get(nameof(WireFrom));

    public static string WireTo => Get(nameof(WireTo));

    public static string WireCsa => Get(nameof(WireCsa));

    public static string WireColor => Get(nameof(WireColor));

    public static string WireSignal => Get(nameof(WireSignal));

    /// <summary>The Devices table (SC-DOC-02): tab title and column headers.</summary>
    public static string DevicesTitle => Get(nameof(DevicesTitle));

    public static string DeviceColumnTag => Get(nameof(DeviceColumnTag));

    public static string DeviceColumnDescription => Get(nameof(DeviceColumnDescription));

    public static string DeviceColumnPart => Get(nameof(DeviceColumnPart));

    public static string DeviceColumnLocation => Get(nameof(DeviceColumnLocation));

    public static string DeviceColumnParent => Get(nameof(DeviceColumnParent));

    public static string DeviceColumnError => Get(nameof(DeviceColumnError));

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
