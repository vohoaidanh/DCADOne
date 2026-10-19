// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Sdk.Canvas;

/// <summary>Registers <see cref="SelectTool"/> for the canvas toolbox, the same way a plugin tool would.</summary>
public sealed class SelectToolContribution : IToolContribution
{
    public string Id => "dcad.select";

    public string DisplayName => "Select";

    public ITool CreateTool() => new SelectTool();
}

/// <summary>Registers <see cref="MoveTool"/> for the canvas toolbox, the same way a plugin tool would.</summary>
public sealed class MoveToolContribution : IToolContribution
{
    public string Id => "dcad.move";

    public string DisplayName => "Move";

    public ITool CreateTool() => new MoveTool();
}

/// <summary>
/// Registers a <see cref="PlaceSymbolTool"/> for one device (e.g. picked from a library panel). Unlike
/// <see cref="SelectToolContribution"/>/<see cref="MoveToolContribution"/>, this contribution is created
/// per use rather than once at startup, since the tool itself needs to know which device to place.
/// </summary>
public sealed class PlaceSymbolToolContribution(DeviceId deviceId, Func<SymbolInstanceId> nextId) : IToolContribution
{
    public string Id => "dcad.place-symbol";

    public string DisplayName => "Place symbol";

    public ITool CreateTool() => new PlaceSymbolTool(deviceId, nextId);
}

/// <summary>Registers a <see cref="WireTool"/>, created per use with the host's wire/id factories.</summary>
public sealed class WireToolContribution(Func<PinRef, PinRef, Wire> wireFactory, Func<WireGraphicId> nextGraphicId) : IToolContribution
{
    public string Id => "dcad.wire";

    public string DisplayName => "Wire";

    public ITool CreateTool() => new WireTool(wireFactory, nextGraphicId);
}
