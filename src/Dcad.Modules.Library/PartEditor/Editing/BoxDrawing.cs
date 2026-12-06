// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>How a part's pins are drawn when it has no drawing yet (D-97).</summary>
public enum PinGrouping
{
    /// <summary>One box of every pin.</summary>
    OneBox,

    /// <summary>One drawing per group of the I/O column: power, inputs, outputs, bus, other (pins not connected left out).</summary>
    ByIoGroup,

    /// <summary>One drawing per port.</summary>
    ByPort,
}

/// <summary>
/// *Generate box drawing* (K-04, D-88): an own drawing redrawn as a box with every part pin - power and ground on the
/// left, then the inputs; the outputs on the right, then the other pins - 5 mm apart, each with its stub and labelled
/// with its name (else its designation), the tag above. The map draws every part pin; one undo step.
/// D-97: the same box drawn per group of pins, as new own drawings - one function each - in one step.
/// </summary>
public static class BoxDrawing
{
    public const double Pitch = 5;

    public const double HalfWidth = 10;

    private const double LabelHeight = 2.5;

    public static IPartEdit Generate(string role, LibrarySymbol basis)
    {
        ArgumentNullException.ThrowIfNull(basis);
        return new ComponentEdit(LibraryStrings.StepGenerateBox, d =>
        {
            if (d.Part.Functions.FirstOrDefault(m => m.Id == role) is not { } map)
            {
                return d;
            }

            var symbol = d.Symbols.TryGetValue(basis.Id, out var own) ? own : basis;
            var (drawn, pinMap) = Box(symbol, AllPins(d.Part), SymbolPinNames(d.Part));
            return FunctionEdits.WithMap(d.WithSymbol(drawn), map with { Points = pinMap });
        });
    }

    /// <summary>D-97: the groups <paramref name="grouping"/> makes of the part's pins, in drawing order, empty ones left
    /// out; the role of each drawing is the group's name (the port's id by port).</summary>
    public static IReadOnlyList<(string Role, IReadOnlyList<(LocalPinRef Ref, PinDef Pin)> Pins)> Groups(Part part, PinGrouping grouping)
    {
        ArgumentNullException.ThrowIfNull(part);
        var pins = AllPins(part);
        IEnumerable<(string Role, IReadOnlyList<(LocalPinRef Ref, PinDef Pin)> Pins)> groups = grouping switch
        {
            PinGrouping.ByPort => part.ConnectionPoints.Select(port => (port.Id, (IReadOnlyList<(LocalPinRef, PinDef)>)[.. pins.Where(p => p.Ref.Port == port.Id)])),
            PinGrouping.ByIoGroup =>
            [
                ("power", [.. pins.Where(p => GroupOf(p.Pin) == "power")]),
                ("inputs", [.. pins.Where(p => GroupOf(p.Pin) == "inputs")]),
                ("outputs", [.. pins.Where(p => GroupOf(p.Pin) == "outputs")]),
                ("bus", [.. pins.Where(p => GroupOf(p.Pin) == "bus")]),
                ("other", [.. pins.Where(p => GroupOf(p.Pin) == "other")]),
            ],
            _ => [("box", pins)],
        };
        return [.. groups.Where(g => g.Pins.Count > 0)];
    }

    /// <summary>
    /// D-97 *Draw N pins*: one new own drawing per group of <see cref="Groups"/>, each a box of its pins and a function
    /// of the part (a role already taken gets <c>-2</c>, <c>-3</c>…), in one step. <paramref name="freeId"/> names each
    /// new symbol in the draft as it grows.
    /// </summary>
    public static IPartEdit DrawGroups(PinGrouping grouping, Func<ComponentDraft, string, SymbolRef> freeId)
    {
        ArgumentNullException.ThrowIfNull(freeId);
        return new ComponentEdit(LibraryStrings.StepDrawPins, d =>
        {
            var names = SymbolPinNames(d.Part);
            foreach (var (group, pins) in Groups(d.Part, grouping))
            {
                var role = group;
                for (var i = 2; d.Part.Functions.Any(m => m.Id == role); i++)
                {
                    role = group + "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                var id = freeId(d, role);
                var title = string.IsNullOrWhiteSpace(d.Part.Mpn) ? role : $"{d.Part.Mpn} {role}";
                var empty = new LibrarySymbol
                {
                    Id = id,
                    Category = d.Part.Group,
                    Names = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("en", title)]),
                };
                var (drawn, pinMap) = Box(empty, pins, names);
                d = FunctionEdits.WithMap(d.WithSymbol(drawn), new PartFunction { Id = role, Type = FunctionTypes.BlackBox, Symbol = id, Points = pinMap });
            }

            return d;
        });
    }

    /// <summary>
    /// D-97: a part pin moved from the drawing that draws it to the drawing of <paramref name="toRole"/>, in one step. Both
    /// must be drawings only this part and one role draw (<see cref="CanTakeMovedPins"/>), so no other role sees a drawing
    /// change under it. A box drawing left as generated (<see cref="IsBox"/>) is drawn again with its new pins; any other
    /// drawing - a box the user added to included - keeps what it has, losing only the point and its stub, or getting the
    /// point under its lowest left pin. Nothing when the pin is not drawn or a drawing cannot take part.
    /// </summary>
    public static IPartEdit MovePin(LocalPinRef pin, string toRole) =>
        new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepMovePin, pin.Pin, toRole), d =>
        {
            var fromMap = d.Part.Functions.FirstOrDefault(m => m.Points.Values.Contains(pin));
            var toMap = d.Part.Functions.FirstOrDefault(m => m.Id == toRole);
            if (fromMap is null || toMap is null || fromMap.Id == toMap.Id || fromMap.Symbol == toMap.Symbol
                || !CanTakeMovedPins(d, fromMap) || !CanTakeMovedPins(d, toMap)
                || !AllPins(d.Part).Any(p => p.Ref == pin))
            {
                return d;
            }

            var source = d.Symbols[fromMap.Symbol];
            var target = d.Symbols[toMap.Symbol];
            var sourceIsBox = IsBox(d, fromMap);
            var targetIsBox = IsBox(d, toMap);
            var names = SymbolPinNames(d.Part);
            var symbolPin = fromMap.Points.First(kv => kv.Value == pin).Key;
            if (sourceIsBox)
            {
                var keep = fromMap.Points.Values.Where(r => r != pin).ToHashSet();
                var (drawn, map) = Box(source, [.. AllPins(d.Part).Where(p => keep.Contains(p.Ref))], names);
                d = FunctionEdits.WithMap(d.WithSymbol(drawn), fromMap with { Points = map });
            }
            else
            {
                d = FunctionEdits.WithMap(
                    d.WithSymbol(source with
                    {
                        Pins = [.. source.Pins.Where(p => p.Id != symbolPin)],
                        Graphics = [.. source.Graphics.Where(g => g.Pin != symbolPin)],
                    }),
                    fromMap with { Points = fromMap.Points.Remove(symbolPin) });
            }

            toMap = d.Part.Functions.First(m => m.Id == toRole);
            if (targetIsBox)
            {
                var take = toMap.Points.Values.Append(pin).ToHashSet();
                var (drawn, map) = Box(target, [.. AllPins(d.Part).Where(p => take.Contains(p.Ref))], names);
                return FunctionEdits.WithMap(d.WithSymbol(drawn), toMap with { Points = map });
            }

            var left = target.Pins.Where(p => p.Outward == Direction.Left).ToList();
            var at = left.Count > 0
                ? new Point2(left.Min(p => p.Position.X), left.Min(p => p.Position.Y) - Pitch)
                : new Point2(-HalfWidth - PinEdits.StubLength, -Pitch);
            while (target.Pins.Any(p => p.Position == at))
            {
                at = new Point2(at.X, at.Y - Pitch);
            }

            return PinEdits.PlaceExistingPin(toRole, target, pin, at, Direction.Left).Apply(d);
        });

    /// <summary>D-97: a drawing a pin may move from or to - the part's own, and drawn by one role only (a drawing two roles
    /// share would change under the other role, whose map would then name points that are gone).</summary>
    public static bool CanTakeMovedPins(ComponentDraft draft, PartFunction map)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(map);
        return draft.Symbols.ContainsKey(map.Symbol) && draft.Part.Functions.Count(m => m.Symbol == map.Symbol) == 1;
    }

    /// <summary>A drawing <see cref="Box"/> made and left as made: drawn again from the pins its map holds, it is the same
    /// drawing. A box the user added to (a line, a text, a moved anchor, a renamed point) is not one, so nothing redraws
    /// that work away.</summary>
    public static bool IsBox(ComponentDraft draft, PartFunction map)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(map);
        if (!draft.Symbols.TryGetValue(map.Symbol, out var symbol))
        {
            return false;
        }

        var held = map.Points.Values.ToHashSet();
        var (drawn, pinMap) = Box(symbol, [.. AllPins(draft.Part).Where(p => held.Contains(p.Ref))], SymbolPinNames(draft.Part));
        return drawn.Equals(symbol) && pinMap.Equals(map.Points);
    }

    /// <summary>The I/O group of a pin (CR-15 column first, its function else); "nc" for a pin not connected.</summary>
    private static string GroupOf(PinDef pin) =>
        pin.Function == PinFunction.NotConnected ? "nc"
        : Power(pin) || Ground(pin) ? "power"
        : Bus(pin) ? "bus"
        : Input(pin) ? "inputs"
        : Output(pin) ? "outputs"
        : "other";

    private static bool Power(PinDef p) => p.Function == PinFunction.Power || p.Io?.Kind == IoKind.PowerIn;

    private static bool Ground(PinDef p) => p.Function == PinFunction.Ground || p.Io?.Kind is IoKind.GroundIn or IoKind.SensorGround;

    private static bool Input(PinDef p) => p.Direction == PinDirection.In || (p.Io is { } io && IoKinds.IsInput(io.Kind));

    private static bool Output(PinDef p) => p.Direction == PinDirection.Out || (p.Io is { } io && IoKinds.IsOutput(io.Kind));

    private static bool Bus(PinDef p) =>
        p.Function is PinFunction.CanH or PinFunction.CanL or PinFunction.LinBus || p.Io?.Kind is IoKind.Can or IoKind.CanFd or IoKind.Lin or IoKind.Ethernet;

    private static List<(LocalPinRef Ref, PinDef Pin)> AllPins(Part part) =>
        [.. part.ConnectionPoints.SelectMany(port => port.Pins.Select(pin => (new LocalPinRef(port.Id, pin.Id), pin)))];

    /// <summary>A symbol pin is named like its part pin; a designation two ports share takes its port (<c>B.1</c>).</summary>
    private static Func<LocalPinRef, string> SymbolPinNames(Part part)
    {
        var ambiguous = AllPins(part).GroupBy(p => p.Ref.Pin, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        return pin => ambiguous.Contains(pin.Pin) ? $"{pin.Port}.{pin.Pin}" : pin.Pin;
    }

    /// <summary>The box of <paramref name="pins"/> drawn into <paramref name="symbol"/> (its graphics, pins and tag
    /// replaced) and the map of its points to the part pins.</summary>
    private static (LibrarySymbol Drawn, Dcad.Core.Collections.ValueDictionary<string, LocalPinRef> Map) Box(
        LibrarySymbol symbol, IReadOnlyList<(LocalPinRef Ref, PinDef Pin)> pins, Func<LocalPinRef, string> symbolPin)
    {
        // Power and ground (by function or by I/O kind), then the inputs, on the left; outputs first on the right (CR-15).
        var left = pins.Where(p => Power(p.Pin)).Concat(pins.Where(p => !Power(p.Pin) && Ground(p.Pin)))
            .Concat(pins.Where(p => !Power(p.Pin) && !Ground(p.Pin) && Input(p.Pin))).ToList();
        var right = pins.Where(p => !left.Contains(p)).OrderBy(p => Output(p.Pin) ? 0 : 1).ToList();
        var rows = Math.Max(1, Math.Max(left.Count, right.Count));
        var bottom = -(rows + 1) * Pitch;

        var graphics = new List<Primitive> { new RectanglePrimitive(new Point2(-HalfWidth, 0), new Point2(HalfWidth, bottom)) };
        var symbolPins = new List<LibrarySymbolPin>();
        var pinMap = new Dictionary<string, LocalPinRef>(StringComparer.Ordinal);
        void Side(List<(LocalPinRef Ref, PinDef Pin)> side, bool isLeft)
        {
            for (var i = 0; i < side.Count; i++)
            {
                var (pinRef, pin) = side[i];
                var id = symbolPin(pinRef);
                var y = -(i + 1) * Pitch;
                var edge = isLeft ? -HalfWidth : HalfWidth;
                var at = new Point2(edge + (isLeft ? -PinEdits.StubLength : PinEdits.StubLength), y);
                symbolPins.Add(new LibrarySymbolPin(id, at, isLeft ? Direction.Left : Direction.Right));
                graphics.Add(new LinePrimitive(at, new Point2(edge, y)) { Pin = id });
                var label = string.IsNullOrWhiteSpace(pin.Name) ? pin.Id : pin.Name;
                graphics.Add(new TextPrimitive(new Point2(edge + (isLeft ? 1 : -1), y), label, LabelHeight,
                    isLeft ? HorizontalAlign.Left : HorizontalAlign.Right, VerticalAlign.Middle));
                pinMap[id] = pinRef;
            }
        }

        Side(left, isLeft: true);
        Side(right, isLeft: false);
        var drawn = symbol with
        {
            Graphics = [.. graphics],
            Pins = [.. symbolPins],
            Anchors = [new SymbolAnchor(SymbolAnchorNames.Tag, new Point2(-HalfWidth, PinEdits.StubLength))],
        };
        return (drawn, Dcad.Core.Collections.ValueDictionary.Create(pinMap));
    }
}
