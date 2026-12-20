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
/// CR-51: each channel has a row that says its name, kind, signal, load and rated current. A box of one channel is a card with the same
/// facts; its pin points down unless it is given a side. Widths follow the part, never what the project says, so typing a signal moves no pin.
/// </summary>
public static class ChannelBox
{
    /// <summary>Between two rows of channels.</summary>
    public const double RowMm = 7.5;

    /// <summary>The grid widths and the pins of the top and the bottom keep.</summary>
    private const double PitchMm = 5;

    /// <summary>From the head to the first row: the words over the columns stand there.</summary>
    private const double FirstRowMm = 10;
    private const double KindMm = 9;
    private const double SignalMm = 28;
    private const double LoadMm = 16;
    private const double MostNameMm = 30;
    private const double CardWidthMm = 35;
    private const double CardSideWidthMm = 45;
    private const double CardHeightMm = 25;
    private const double CardHeadMm = 7.5;
    private const string OwnSymbols = "dcad.iec/";

    /// <summary>Long enough for a pin number of three digits beside it.</summary>
    private const double StubMm = 5;
    private const double MinWidthMm = 50;
    private const double HeadMm = 10;
    private const double NameHeightMm = 2;

    /// <summary>What a channel says, its name first, as high as any property text.</summary>
    private const double FactHeightMm = 2.5;
    private const double RuleMm = 0.13;
    private const double MarginMm = 1.5;

    /// <summary>An estimate of a character's width against its height; the names of channels are bold.</summary>
    private const double CharWidthRatio = 0.67;

    /// <summary>The fewest I/O channels of a part that is offered as a box.</summary>
    private const int FewestChannels = 4;

    /// <summary>The drawing of the box; null when it names no function the part has.</summary>
    public static SymbolDef? Draw(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance instance)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(instance);
        var isCard = instance.Box.Count == 1;
        var sides = new Dictionary<BoxSide, List<Row>>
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
                    var side = item.Side ?? (isCard ? BoxSide.Bottom : SideOf(block?.Io, point, PartPins.FindPinDef(part, pin)));
                    sides[side].Add(new Row(pin, NameOf(part, function, block, pin), order.Count == 0 || !sides.Values.Any(s => s.Exists(r => r.Function == item.Id)) ? item.Id : null, block?.Io, function.Points.Count == 1));
                    order.Add(pin);
                }
            }
        }

        if (order.Count == 0)
        {
            return null;
        }

        var isPartial = PartPins.Enumerate(part).Any(p => !order.Contains(p));
        return isCard ? DrawCard(sides.Single(s => s.Value.Count > 0), instance.Box[0].Id, order, isPartial) : Draw(sides, order, isPartial, NameWidth(document, catalog, part, functions.Values));
    }

    /// <summary>What the box writes inside at <paramref name="pin"/> of a channel with several pins: the pin's name; empty for the one pin of a
    /// channel, whose name is the channel's (<see cref="ChannelFact.Name"/>).</summary>
    public static string PinText(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance instance, LocalPinRef pin)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (PartFunctions.Of(document, catalog, part).FirstOrDefault(f => instance.Draws(f.Id) && f.Points.Values.Contains(pin)) is not { } function)
        {
            return string.Empty;
        }

        FunctionTypes.TryFind(document, catalog, function.Type, out var block);
        return function.Points.Count == 1 ? string.Empty : NameOf(part, function, block, pin);
    }

    /// <summary>CR-51: what the box says of a channel (<see cref="TextField.TryChannel"/>): its name, its kind as it is set now, the
    /// signal, or what it goes to with the current the channel gives; empty when the project says nothing.</summary>
    public static string ChannelText(ProjectDocument document, IPartCatalog catalog, Part part, Device device, string function, ChannelFact fact)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(device);
        var channel = DeviceIo.Find(document, catalog, device, function);
        var own = PartFunctions.Find(document, catalog, part, function);
        switch (fact)
        {
            case ChannelFact.Name:
                return own is { Points.Count: 1 } && FunctionTypes.TryFind(document, catalog, own.Type, out var type) ? NameOf(part, own, type, own.Points.Values.First())
                    : own is { Points.Count: 1 } ? NameOf(part, own, null, own.Points.Values.First())
                    : string.Empty;
            case ChannelFact.Kind:
                return channel is not null ? ShortName(channel.Kind)
                    : own is not null && FunctionTypes.TryFind(document, catalog, own.Type, out var block) && block.Io is { } kind ? ShortName(kind)
                    : string.Empty;
            case ChannelFact.Signal:
                return channel?.Signal ?? string.Empty;
            default:
                var load = channel?.Load is { } id && document.Devices.TryGetValue(id, out var to) ? to.Tag : string.Empty;
                var most = (channel?.Values ?? own?.Values)?.GetValueOrDefault(DeviceIo.MaxCurrent) is { Length: > 0 } stored
                    && DeviceProperties.Definition(catalog, DeviceIo.MaxCurrent) is { } definition ? definition.FormatValue(stored) : string.Empty;
                return string.Join(" · ", new[] { load, most }.Where(s => s.Length > 0));
        }
    }

    /// <summary>A channel kind as a drawing writes it, the same in every language.</summary>
    public static string ShortName(IoKind kind) => kind switch
    {
        IoKind.DigitalIn => "DI",
        IoKind.AnalogInVoltage => "AI",
        IoKind.AnalogInCurrent => "AI mA",
        IoKind.AnalogInResistive => "AI Ω",
        IoKind.FrequencyIn => "FI",
        IoKind.HighSideOut => "HS",
        IoKind.LowSideOut => "LS",
        IoKind.HalfBridgeOut => "HB",
        IoKind.PwmOut => "PWM",
        IoKind.AnalogOut => "AO",
        IoKind.SensorSupply => "VREF",
        IoKind.SensorGround or IoKind.GroundIn => "GND",
        IoKind.PowerIn => "PWR",
        IoKind.Can => "CAN",
        IoKind.CanFd => "CAN FD",
        IoKind.Lin => "LIN",
        IoKind.Ethernet => "ETH",
        _ => string.Empty,
    };

    /// <summary>CR-51: whether <paramref name="function"/> drawn alone is a card: an I/O channel that would be drawn by dcad's own symbol. A
    /// symbol of a company's library that was chosen, or is the first of its type, is kept.</summary>
    public static bool IsCardOf(ProjectDocument document, IPartCatalog catalog, Part part, string? function, SymbolRef? chosen = null) =>
        function is not null && PartFunctions.Find(document, catalog, part, function) is { } own
        && FunctionTypes.TryFind(document, catalog, own.Type, out var block) && block.Io is not null
        && (chosen ?? SymbolResolver.SymbolOf(document, catalog, own)) is var symbol
        && (symbol is null || symbol.Value.ToString().StartsWith(OwnSymbols, StringComparison.Ordinal));

    /// <summary>CR-51: <paramref name="alone"/>, a symbol of one function, as the card of its channel. A card is not turned: its turn says
    /// which way the pin points, down when it is not turned.</summary>
    public static SymbolInstance Card(SymbolInstance alone)
    {
        ArgumentNullException.ThrowIfNull(alone);
        return alone.Function is not { } function ? alone
            : alone with { Function = null, Symbol = null, Box = [new BoxFunction(function, Turned(null, alone.Rotation, alone.Mirrored))], Rotation = Rotation.R0, Mirrored = false };
    }

    /// <summary>The side of a card after a turn (counter-clockwise), then a mirror left to right; null = down, as a card is by itself.</summary>
    public static BoxSide? Turned(BoxSide? side, Rotation by, bool mirror)
    {
        BoxSide[] round = [BoxSide.Bottom, BoxSide.Right, BoxSide.Top, BoxSide.Left];
        var now = round[(Array.IndexOf(round, side ?? BoxSide.Bottom) + (int)by) % round.Length];
        now = !mirror ? now : now switch { BoxSide.Left => BoxSide.Right, BoxSide.Right => BoxSide.Left, _ => now };
        return now == BoxSide.Bottom ? null : now;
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

    /// <summary>A pin of the box; <paramref name="Function"/> on the first pin of a channel, whose row says what the channel is.</summary>
    private sealed record Row(LocalPinRef Pin, string Name, string? Function, IoKind? Kind, bool IsOnly);

    private static bool IsInput(IoKind? kind) =>
        kind is IoKind.DigitalIn or IoKind.FrequencyIn or IoKind.AnalogInVoltage or IoKind.AnalogInCurrent or IoKind.AnalogInResistive;

    private static bool IsOutput(IoKind? kind) =>
        kind is IoKind.HighSideOut or IoKind.LowSideOut or IoKind.HalfBridgeOut or IoKind.PwmOut or IoKind.AnalogOut;

    private static SymbolAnchor Says(string function, ChannelFact fact, double x, double y, HorizontalAlign align, double most) =>
        new(TextField.AnchorName(TextField.Channel(function, fact)), new Point2(x, y - (FactHeightMm / 2)), align) { MaxWidthMm = most };

    /// <summary>The box being drawn: its lines, pins and the places of its texts.</summary>
    private sealed class Drawing(double width, double bottom)
    {
        private readonly Dictionary<LocalPinRef, SymbolPinAnchor> _pins = [];

        public List<Primitive> Graphics { get; } = [new RectanglePrimitive(new Point2(0, 0), new Point2(width, bottom))];

        public List<SymbolAnchor> Anchors { get; } = [];

        public void Line(double x1, double y1, double x2, double y2) => Graphics.Add(new LinePrimitive(new Point2(x1, y1), new Point2(x2, y2)));

        public void Pin(LocalPinRef pin, BoxSide side, double along)
        {
            var (body, outward, stub) = side switch
            {
                BoxSide.Left => (new Point2(0, along), Direction.Left, new Point2(-StubMm, 0)),
                BoxSide.Right => (new Point2(width, along), Direction.Right, new Point2(StubMm, 0)),
                BoxSide.Top => (new Point2(along, 0), Direction.Up, new Point2(0, StubMm)),
                _ => (new Point2(along, bottom), Direction.Down, new Point2(0, -StubMm)),
            };
            Graphics.Add(new LinePrimitive(body, body + stub));
            _pins[pin] = new SymbolPinAnchor(pin, body + stub, outward);
        }

        /// <summary>A fine line between two channels.</summary>
        public void Rule(double x1, double y, double x2) =>
            Graphics.Add(new LinePrimitive(new Point2(x1, y), new Point2(x2, y)) { Style = new PrimitiveStyle { StrokeWidthMm = RuleMm } });

        /// <summary>The name at a pin: the channel's when the pin is its only one, else the pin's. <paramref name="middle"/> is the height it is
        /// centred on.</summary>
        public void Name(Row row, double x, double middle, HorizontalAlign align, double most) =>
            Anchors.Add(new SymbolAnchor(
                row is { Function: { } channel, IsOnly: true } ? TextField.AnchorName(TextField.Channel(channel, ChannelFact.Name)) : TextField.PinName(row.Pin),
                new Point2(x, middle - ((row.IsOnly ? FactHeightMm : NameHeightMm) / 2)),
                align)
            { MaxWidthMm = most });

        public SymbolDef Done(List<LocalPinRef> order, bool isPartial) => new()
        {
            Id = "box",
            Graphics = ValueList.From(Graphics),
            PinAnchors = ValueList.From(order.Select(p => _pins[p])),
            Anchors = ValueList.From(Anchors),
            IsPartial = isPartial,
        };
    }

    /// <summary>CR-51: one channel: the device and its part on top, then the channel with its kind, its signal, its load.</summary>
    private static SymbolDef DrawCard(KeyValuePair<BoxSide, List<Row>> pins, string function, List<LocalPinRef> order, bool isPartial)
    {
        var (side, rows) = pins;
        var beside = side is BoxSide.Left or BoxSide.Right;
        var many = rows.Count > 1;
        var step = Math.Max(2 * PitchMm, Step(rows));
        var width = beside ? Math.Max(CardSideWidthMm, Whole(Longest(rows) + KindMm + (3 * MarginMm)))
            : Math.Max(CardWidthMm, many ? (rows.Count + 1) * step : 0);

        // Several pins on top or below name themselves beside their stubs, in a line of their own.
        var names = many && !beside ? PitchMm : 0;
        var top = side == BoxSide.Top ? -names : 0;
        var first = top - CardHeadMm - PitchMm;
        var last = beside ? first - ((rows.Count - 1) * PitchMm) : first;
        var drawing = new Drawing(width, beside ? last - (CardHeightMm - CardHeadMm - PitchMm) : -(CardHeightMm + names));
        drawing.Line(0, top - CardHeadMm, width, top - CardHeadMm);
        drawing.Anchors.Add(new SymbolAnchor(TextField.AnchorName(TextField.Tag), new Point2(MarginMm, top - CardHeadMm + 2)));
        drawing.Anchors.Add(new SymbolAnchor(TextField.AnchorName(TextField.Part), new Point2(width - MarginMm, top - CardHeadMm + 2), HorizontalAlign.Right) { MaxWidthMm = width / 2 });

        // The channel reads from the side its pin is on; what it is stands opposite.
        var right = side == BoxSide.Right;
        var (near, far) = right ? (width - MarginMm, MarginMm) : (MarginMm, width - MarginMm);
        var (nearAlign, farAlign) = right ? (HorizontalAlign.Right, HorizontalAlign.Left) : (HorizontalAlign.Left, HorizontalAlign.Right);
        var across = width - (2 * MarginMm);
        for (var i = 0; i < rows.Count; i++)
        {
            var along = beside ? first - (i * PitchMm) : many ? (i + 1) * step : width / 2;
            drawing.Pin(rows[i].Pin, side, along);
            if (many && !beside)
            {
                drawing.Name(rows[i], along, side == BoxSide.Top ? -MarginMm - (NameHeightMm / 2) : -(CardHeightMm + names) + MarginMm + (NameHeightMm / 2), HorizontalAlign.Center, step - 1);
            }
            else
            {
                drawing.Name(rows[i], near, beside ? along : first, nearAlign, across - KindMm);
            }
        }

        drawing.Anchors.Add(many && !beside
            ? Says(function, ChannelFact.Kind, MarginMm, first, HorizontalAlign.Left, across)
            : Says(function, ChannelFact.Kind, far, first, farAlign, KindMm));
        drawing.Anchors.Add(Says(function, ChannelFact.Signal, near, last - PitchMm, nearAlign, across));
        drawing.Anchors.Add(Says(function, ChannelFact.Load, near, last - (2 * PitchMm) + 0.5, nearAlign, across));
        return drawing.Done(order, isPartial);
    }

    private static SymbolDef Draw(Dictionary<BoxSide, List<Row>> sides, List<LocalPinRef> order, bool isPartial, double name)
    {
        var (left, right, top, bottom) = (sides[BoxSide.Left], sides[BoxSide.Right], sides[BoxSide.Top], sides[BoxSide.Bottom]);
        var (topStep, bottomStep) = (Step(top), Step(bottom));
        var half = Whole(MarginMm + name + KindMm + SignalMm + LoadMm);
        var halves = (left.Count > 0 ? 1 : 0) + (right.Count > 0 ? 1 : 0);
        var width = new[] { MinWidthMm, halves * half, (top.Count + 1) * topStep, (bottom.Count + 1) * bottomStep }.Max();
        var rows = Math.Max(left.Count, right.Count);
        double RowY(int row) => -(HeadMm + FirstRowMm + (row * RowMm));
        var under = rows == 0 ? -(HeadMm + PitchMm) : RowY(rows - 1) - PitchMm;
        var drawing = new Drawing(width, under - (bottom.Count > 0 ? PitchMm : 0));
        drawing.Line(0, -HeadMm, width, -HeadMm);
        if (halves == 2)
        {
            drawing.Line(width / 2, -HeadMm, width / 2, under);
        }

        if (bottom.Count > 0 && rows > 0)
        {
            drawing.Line(0, under, width, under);
        }

        drawing.Anchors.Add(new SymbolAnchor(TextField.AnchorName(TextField.Tag), new Point2(MarginMm, -HeadMm + MarginMm)));
        drawing.Anchors.Add(new SymbolAnchor(TextField.AnchorName(TextField.Description), new Point2(width / 2, -HeadMm + MarginMm), HorizontalAlign.Center) { MaxWidthMm = width / 3 });
        drawing.Anchors.Add(new SymbolAnchor(TextField.AnchorName(TextField.Part), new Point2(width - MarginMm, -HeadMm + MarginMm), HorizontalAlign.Right) { MaxWidthMm = width / 3 });

        void Column(List<Row> pins, BoxSide side)
        {
            // Outwards in: the name at the pin, then the kind, the signal, and the load at the middle.
            var (from, inward, align, back) = side == BoxSide.Left ? (0.0, 1, HorizontalAlign.Left, HorizontalAlign.Right) : (width, -1, HorizontalAlign.Right, HorizontalAlign.Left);
            double At(double depth) => from + (inward * depth);
            for (var i = 0; i < pins.Count; i++)
            {
                var y = RowY(i);
                drawing.Pin(pins[i].Pin, side, y);
                drawing.Name(pins[i], At(MarginMm), y, align, name);
                if (pins[i].Function is { } function)
                {
                    drawing.Anchors.Add(Says(function, ChannelFact.Kind, At(MarginMm + name), y, align, KindMm));
                    drawing.Anchors.Add(Says(function, ChannelFact.Signal, At(MarginMm + name + KindMm), y, align, SignalMm - 1));
                    drawing.Anchors.Add(Says(function, ChannelFact.Load, At(half - MarginMm), y, back, LoadMm));
                }

                if (i + 1 < pins.Count)
                {
                    drawing.Rule(At(0), y - (RowMm / 2), At(half));
                }
            }

            // The two words are the same in every language of a drawing, as the short names of the kinds.
            var word = pins.Count == 0 ? null : pins.TrueForAll(p => IsInput(p.Kind)) ? "INPUT" : pins.TrueForAll(p => IsOutput(p.Kind)) ? "OUTPUT" : null;
            if (word is not null)
            {
                drawing.Graphics.Add(new TextPrimitive(new Point2(At(MarginMm), -HeadMm - 3.5), word, NameHeightMm) { HAlign = align });
            }
        }

        Column(left, BoxSide.Left);
        Column(right, BoxSide.Right);
        for (var i = 0; i < top.Count; i++)
        {
            drawing.Pin(top[i].Pin, BoxSide.Top, (i + 1) * topStep);
            drawing.Name(top[i], (i + 1) * topStep, -MarginMm - (FactHeightMm / 2), HorizontalAlign.Center, topStep - 1);
        }

        for (var i = 0; i < bottom.Count; i++)
        {
            drawing.Pin(bottom[i].Pin, BoxSide.Bottom, (i + 1) * bottomStep);
            drawing.Name(bottom[i], (i + 1) * bottomStep, under - PitchMm + 1 + (FactHeightMm / 2), HorizontalAlign.Center, bottomStep - 1);
        }

        return drawing.Done(order, isPartial);
    }

    /// <summary>The column of names: for the longest name any channel of the part has, so a channel added later moves no pin.</summary>
    private static double NameWidth(ProjectDocument document, IPartCatalog catalog, Part part, IEnumerable<PartFunction> functions)
    {
        var longest = 0;
        foreach (var function in functions)
        {
            FunctionTypes.TryFind(document, catalog, function.Type, out var block);
            longest = function.Points.Values.Select(pin => NameOf(part, function, block, pin).Length).Append(longest).Max();
        }

        return Math.Min(MostNameMm, Whole((longest * FactHeightMm * CharWidthRatio) + MarginMm));
    }

    /// <summary>Between two pins of the top or the bottom, whose names stand side by side.</summary>
    private static double Step(List<Row> pins) => Math.Max(PitchMm, Whole(Longest(pins) + MarginMm));

    private static double Longest(IEnumerable<Row> pins) => pins.Max(p => (int?)p.Name.Length) * FactHeightMm * CharWidthRatio ?? 0;

    /// <summary>In whole pitches, so every pin stays on the grid.</summary>
    private static double Whole(double mm) => Math.Ceiling(mm / PitchMm) * PitchMm;
}
