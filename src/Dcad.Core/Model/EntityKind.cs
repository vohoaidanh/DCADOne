// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>The kinds of <see cref="EntityRef"/> (CORE-E1). Open: a plugin's own kind is <c>ext:&lt;plugin id&gt;/&lt;name&gt;</c>.</summary>
public static class EntityKind
{
    public const string Device = "device";
    public const string Wire = "wire";
    public const string Cable = "cable";
    public const string Harness = "harness";
    public const string Sheet = "sheet";
    public const string Network = "network";
    public const string Symbol = "symbol";
    public const string WireGraphic = "wire-graphic";
    public const string Label = "label";
    public const string Text = "text";
    public const string SheetGraphic = "sheet-graphic";
    public const string Node = "node";
    public const string Segment = "segment";
    public const string Protection = "protection";

    /// <summary><see cref="EntityRef.Sub"/> is the port.</summary>
    public const string HarnessConnector = "harness-connector";

    /// <summary><see cref="EntityRef.Sub"/> is "port/cavity".</summary>
    public const string Cavity = "cavity";

    /// <summary>What a plugin's kind starts with.</summary>
    public const string ExtensionPrefix = "ext:";
}
