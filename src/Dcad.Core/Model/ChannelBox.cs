// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// CR-50: how a placed symbol that draws several functions of its device looks (EPLAN's PLC box, <see cref="SymbolInstance.Box"/>):
/// inputs and buses on the left, outputs on the right, supplies on top, grounds below, in the order the box lists them. The insertion
/// point is the upper left corner, so a channel added at the end leaves every pin above it where its wire is. Asked only through
/// <see cref="SymbolResolver.ForInstance(ProjectDocument, IPartCatalog, Part, SymbolInstance)"/>.
/// </summary>
public static class ChannelBox
{
    /// <summary>Between two pins of one side.</summary>
    public const double PitchMm = 5;

    /// <summary>Long enough for a pin number of three digits beside it.</summary>
    private const double StubMm = 5;
    private const double MinWidthMm = 50;
    private const double HeadMm = 10;
    private const double NameHeightMm = 2;
    private const double MarginMm = 1.5;

    /// <summary>An estimate of a character's width against its height.</summary>
    private const double CharWidthRatio = 0.6;

    /// <summary>The fewest I/O channels of a part that is offered as a box.</summary>
    private const int FewestChannels = 4;

    /// <summary>The drawing of the box; null when it names no function the part has.</summary>
    public static SymbolDef? Draw(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance instance)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(instance);
        var sides = new Dictionary<BoxSide, List<(LocalPinRef Pin, string Name)>>
        {
            [BoxSide.Left] = [],
            [BoxSide.Right] = [],
            [BoxSide.Top] = [],
            [BoxSide.Bottom] = [],
        };
        var order = new List<LocalPinRef>();
        var functions = PartFunctions.Of(document, catalog, part).DistinctBy(f => f.Id).ToDictionary(f => f.Id, StringComparer.Ordinal);
        foreach (var item in instance.Box)
        {
            if (!functions.TryGetValue(item.Id, out var function))
            {
                continue;
            }

            FunctionTypes.TryFind(document, catalog, function.Type, out var block);
            foreach (var (point, pin) in PointsOf(function, block))
            {
                if (!order.Contains(pin))
                {
                    sides[item.Side ?? SideOf(block?.Io, point, PartPins.FindPinDef(part, pin))].Add((pin, NameOf(part, function, block, pin)));
                    order.Add(pin);
                }
            }
        }

        return order.Count == 0 ? null : Draw(sides, order, isPartial: PartPins.Enumerate(part).Any(p => !order.Contains(p)));
    }

    /// <summary>
    /// What the box writes inside at <paramref name="pin"/>: the channel's name (of a channel with several pins the pin's), then the signal
    /// the project gave the channel; empty when the box does not show the pin.
    /// </summary>
    public static string PinText(ProjectDocument document, IPartCatalog catalog, Part part, Device device, SymbolInstance instance, LocalPinRef pin)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(instance);
        if (PartFunctions.Of(document, catalog, part).FirstOrDefault(f => instance.Draws(f.Id) && f.Points.Values.Contains(pin)) is not { } function)
        {
            return string.Empty;
        }

        FunctionTypes.TryFind(document, catalog, function.Type, out var block);
        var name = NameOf(part, function, block, pin);
        return function.Points.Count == 1 && device.Functions.GetValueOrDefault(function.Id)?.Signal is { Length: > 0 } signal ? $"{name} {signal}".Trim() : name;
    }

    /// <summary>Whether a part is offered as a box: a controller, whose channels are many and small.</summary>
    public static bool Suits(ProjectDocument document, IPartCatalog catalog, Part part) =>
        PartFunctions.Of(document, catalog, part).Count(f => FunctionTypes.TryFind(document, catalog, f.Type, out var block) && block.Io is not null) >= FewestChannels;

    /// <summary>The side the pins of a function leave from when the box does not say: that of its first point.</summary>
    public static BoxSide SideOf(ProjectDocument document, IPartCatalog catalog, Part part, PartFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        FunctionTypes.TryFind(document, catalog, function.Type, out var block);
        var (point, pin) = PointsOf(function, block).FirstOrDefault();
        return point is null ? BoxSide.Left : SideOf(block?.Io, point, PartPins.FindPinDef(part, pin));
    }

    /// <summary>
    /// A part change: the functions of a box that <paramref name="part"/> has, with those that hold a pin a wire is drawn to
    /// (<paramref name="drawnTo"/>); null when the part has no function for such a pin.
    /// </summary>
    internal static ValueList<BoxFunction>? Follow(ProjectDocument document, IPartCatalog catalog, Part part, IEnumerable<BoxFunction> wanted, IReadOnlyCollection<LocalPinRef> drawnTo)
    {
        var functions = PartFunctions.Of(document, catalog, part);
        var kept = wanted.Where(w => functions.Any(f => f.Id == w.Id)).DistinctBy(w => w.Id).ToList();
        foreach (var pin in drawnTo)
        {
            if (functions.FirstOrDefault(f => f.Points.Values.Contains(pin)) is not { } holds)
            {
                return null;
            }

            if (!kept.Exists(k => k.Id == holds.Id))
            {
                kept.Add(new BoxFunction(holds.Id));
            }
        }

        return kept.Count == 0 ? null : ValueList.From(kept);
    }

    private static IEnumerable<(string Point, LocalPinRef Pin)> PointsOf(PartFunction function, FunctionDefinition? block) =>
        block is null || block.IsDynamic
            ? function.Points.OrderBy(p => p.Key, PartFunctions.DynamicOrder.Instance).Select(p => (p.Key, p.Value))
            : block.Points.Where(function.Points.ContainsKey).Select(p => (p, function.Points[p]));

    private static BoxSide SideOf(IoKind? kind, string point, PinDef? pin) => kind switch
    {
        IoKind.PowerIn => point == "M" || pin?.Role == PinRole.Ground ? BoxSide.Bottom : BoxSide.Top,
        IoKind.GroundIn or IoKind.SensorGround => BoxSide.Bottom,
        IoKind.HighSideOut or IoKind.LowSideOut or IoKind.HalfBridgeOut or IoKind.PwmOut or IoKind.AnalogOut or IoKind.SensorSupply => BoxSide.Right,
        null or IoKind.Other => pin switch
        {
            { Role: PinRole.Power } => BoxSide.Top,
            { Role: PinRole.Ground } => BoxSide.Bottom,
            { Direction: PinDirection.Out } => BoxSide.Right,
            _ => BoxSide.Left,
        },
        _ => BoxSide.Left,
    };

    private static string NameOf(Part part, PartFunction function, FunctionDefinition? block, LocalPinRef pin)
    {
        var def = PartPins.FindPinDef(part, pin);
        var ofTheChannel = function.Points.Count == 1 || (block?.Io == IoKind.PowerIn && def?.Role != PinRole.Ground);
        return ofTheChannel && function.Name.Length > 0 ? function.Name
            : def?.Name is { Length: > 0 } name ? name
            : function.Name;
    }

    private static SymbolDef Draw(Dictionary<BoxSide, List<(LocalPinRef Pin, string Name)>> sides, List<LocalPinRef> order, bool isPartial)
    {
        var (left, right, top, bottom) = (sides[BoxSide.Left], sides[BoxSide.Right], sides[BoxSide.Top], sides[BoxSide.Bottom]);
        var (topStep, bottomStep) = (Step(top), Step(bottom));
        var width = new[] { MinWidthMm, 2 * Whole(Longest(left.Concat(right)) + (2 * MarginMm)), (top.Count + 1) * topStep, (bottom.Count + 1) * bottomStep }.Max();
        var rows = Math.Max(left.Count, right.Count);
        var edge = -(HeadMm + ((rows + 1) * PitchMm) + (bottom.Count > 0 ? PitchMm : 0));
        double RowY(int row) => -(HeadMm + ((row + 1) * PitchMm));

        var graphics = new List<Primitive>
        {
            new RectanglePrimitive(new Point2(0, 0), new Point2(width, edge)),
            new LinePrimitive(new Point2(0, -HeadMm), new Point2(width, -HeadMm)),
        };
        var pins = new Dictionary<LocalPinRef, SymbolPinAnchor>();
        var anchors = new List<SymbolAnchor>
        {
            new(TextField.AnchorName(TextField.Tag), new Point2(MarginMm, -HeadMm + MarginMm)),
            new(TextField.AnchorName(TextField.Part), new Point2(width - MarginMm, -HeadMm + MarginMm), HorizontalAlign.Right),
        };

        void Add((LocalPinRef Pin, string Name) item, Point2 body, Direction outward, Point2 name, HorizontalAlign align, double most)
        {
            var end = body + (outward switch
            {
                Direction.Left => new Point2(-StubMm, 0),
                Direction.Right => new Point2(StubMm, 0),
                Direction.Up => new Point2(0, StubMm),
                _ => new Point2(0, -StubMm),
            });
            graphics.Add(new LinePrimitive(body, end));
            pins[item.Pin] = new SymbolPinAnchor(item.Pin, end, outward);
            anchors.Add(new SymbolAnchor(TextField.PinName(item.Pin), name, align) { MaxWidthMm = most });
        }

        var half = (right.Count == 0 || left.Count == 0 ? width : width / 2) - (2 * MarginMm);
        for (var i = 0; i < left.Count; i++)
        {
            Add(left[i], new Point2(0, RowY(i)), Direction.Left, new Point2(MarginMm, RowY(i) - (NameHeightMm / 2)), HorizontalAlign.Left, half);
        }

        for (var i = 0; i < right.Count; i++)
        {
            Add(right[i], new Point2(width, RowY(i)), Direction.Right, new Point2(width - MarginMm, RowY(i) - (NameHeightMm / 2)), HorizontalAlign.Right, half);
        }

        for (var i = 0; i < top.Count; i++)
        {
            var x = (i + 1) * topStep;
            Add(top[i], new Point2(x, 0), Direction.Up, new Point2(x, -MarginMm - NameHeightMm), HorizontalAlign.Center, topStep - 1);
        }

        for (var i = 0; i < bottom.Count; i++)
        {
            var x = (i + 1) * bottomStep;
            Add(bottom[i], new Point2(x, edge), Direction.Down, new Point2(x, edge + MarginMm), HorizontalAlign.Center, bottomStep - 1);
        }

        return new SymbolDef
        {
            Id = "box",
            Graphics = ValueList.From(graphics),
            PinAnchors = ValueList.From(order.Select(p => pins[p])),
            Anchors = ValueList.From(anchors),
            IsPartial = isPartial,
        };
    }

    /// <summary>Between two pins of the top or the bottom, whose names stand side by side.</summary>
    private static double Step(List<(LocalPinRef Pin, string Name)> pins) => Math.Max(PitchMm, Whole(Longest(pins) + MarginMm));

    private static double Longest(IEnumerable<(LocalPinRef Pin, string Name)> pins) => pins.Max(p => (int?)p.Name.Length) * NameHeightMm * CharWidthRatio ?? 0;

    /// <summary>In whole pitches, so every pin stays on the grid.</summary>
    private static double Whole(double mm) => Math.Ceiling(mm / PitchMm) * PitchMm;
}
