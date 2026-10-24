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

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
