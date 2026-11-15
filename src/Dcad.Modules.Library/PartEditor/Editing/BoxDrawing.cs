// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// *Generate box drawing* (K-04, D-88): an own drawing redrawn as a box with every part pin - power and ground on the
/// left, then the inputs; the outputs on the right, then the other pins - 5 mm apart, each with its stub and labelled
/// with its name (else its designation), the tag above. The map draws every part pin; one undo step.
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
            if (d.Part.SymbolMaps.FirstOrDefault(m => m.Role == role) is not { } map)
            {
                return d;
            }

            var symbol = d.Symbols.TryGetValue(basis.Id, out var own) ? own : basis;
            var pins = d.Part.Ports.SelectMany(port => port.Pins.Select(pin => (Ref: new LocalPinRef(port.Id, pin.Id), Pin: pin))).ToList();
            var ambiguous = pins.GroupBy(p => p.Ref.Pin, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
            string SymbolPin(LocalPinRef pin) => ambiguous.Contains(pin.Pin) ? $"{pin.Port}.{pin.Pin}" : pin.Pin;

            var left = pins.Where(p => p.Pin.Function == PinFunction.Power).Concat(pins.Where(p => p.Pin.Function == PinFunction.Ground))
                .Concat(pins.Where(p => p.Pin.Function is not (PinFunction.Power or PinFunction.Ground) && p.Pin.Direction == PinDirection.In)).ToList();
            var right = pins.Where(p => !left.Contains(p)).OrderBy(p => p.Pin.Direction == PinDirection.Out ? 0 : 1).ToList();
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
                    var id = SymbolPin(pinRef);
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
            return FunctionEdits.WithMap(d.WithSymbol(drawn), map with { PinMap = Dcad.Core.Collections.ValueDictionary.Create(pinMap) });
        });
    }
}
