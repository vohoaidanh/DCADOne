// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.Engine.Reports;

namespace Dcad.Engine.Numbering;

/// <summary>The order RENUMBER gives wires their numbers in (RP-07).</summary>
public enum WireOrder
{
    /// <summary>By page, then left to right, top to bottom (where each wire is first drawn); wires never drawn last.</summary>
    ByPosition,

    /// <summary>By signal name (natural order), then by position.</summary>
    BySignal,
}

/// <summary>What RENUMBER renumbers (RP-07): which wires (null = every wire), from which number, by which step.</summary>
public sealed record RenumberRequest
{
    /// <summary>The wires to renumber; null = all. Locked wires among them keep their numbers.</summary>
    public IReadOnlyCollection<WireId>? Wires { get; init; }

    public int Start { get; init; } = 1;

    public int Step { get; init; } = 1;

    public string Prefix { get; init; } = string.Empty;

    public WireOrder Order { get; init; }
}

/// <summary>One wire's change of number.</summary>
public sealed record WireRenumber(WireId Wire, string From, string To);

/// <summary>
/// Proposes new numbers for unlocked wires per docs/06-harness-engine.md section 2. A pure function:
/// applying the result is a separate step (Dcad.Core.Commands.Wires.RenumberWires), since Dcad.Core
/// cannot depend on Dcad.Engine.
/// </summary>
public static class WireNumberer
{
    /// <summary>
    /// Numbers for every wire with <c>NumberLocked = false</c>, ordered by sheet number, then the
    /// position of the first wire graphic left to right and top to bottom (approximated by the start
    /// anchor position), then by id for wires without a graphic. Locked wires are left untouched.
    /// </summary>
    public static ValueDictionary<WireId, string> Propose(ProjectDocument document, NetSet nets, WireNumbering settings)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(nets);
        ArgumentNullException.ThrowIfNull(settings);

        var earliest = EarliestGraphicPositions(document);
        var ordered = document.Wires.Values
            .Where(w => !w.NumberLocked)
            .Select(w => (Wire: w, Key: earliest.TryGetValue(w.Id, out var p) ? new OrderKey(p.Sheet, p.X, p.Y, w.Id) : new OrderKey(int.MaxValue, 0, 0, w.Id)))
            .OrderBy(x => x.Key)
            .Select(x => x.Wire)
            .ToList();

        var numbers = settings.Scheme switch
        {
            WireNumberingScheme.PerSheet => PerSheet(document, ordered, settings),
            WireNumberingScheme.BySignal => BySignal(nets, ordered, settings),
            _ => Sequential(ordered, settings),
        };

        return ValueDictionary.Create(numbers.Select(n => KeyValuePair.Create(n.Id, n.Number))); // throws if a scheme numbered a wire twice
    }

    /// <summary>
    /// RP-07: new numbers for the unlocked wires of <paramref name="request"/>, in its order, from its start by its step;
    /// a number another wire keeps (a locked one, or one left out of the request) is skipped, never reused. Only the
    /// wires whose number changes are returned, in numbering order. A pure function: the caller applies it as one step.
    /// </summary>
    public static IReadOnlyList<WireRenumber> Renumber(ProjectDocument document, NetSet nets, RenumberRequest request)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(nets);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Step, 1, nameof(request));
        ArgumentOutOfRangeException.ThrowIfNegative(request.Start, nameof(request));

        var chosen = request.Wires is { } wires ? wires.ToHashSet() : null;
        bool Renumbered(Wire wire) => !wire.NumberLocked && (chosen is null || chosen.Contains(wire.Id));
        var kept = document.Wires.Values.Where(w => !Renumbered(w)).Select(w => w.Number).ToHashSet(StringComparer.Ordinal);

        var earliest = EarliestGraphicPositions(document);
        OrderKey Position(Wire w) => earliest.TryGetValue(w.Id, out var p) ? new OrderKey(p.Sheet, p.X, p.Y, w.Id) : new OrderKey(int.MaxValue, 0, 0, w.Id);
        var candidates = document.Wires.Values.Where(Renumbered);
        var ordered = request.Order == WireOrder.BySignal
            ? candidates.OrderBy(w => nets.TryGetByWire(w.Id)?.SignalName ?? string.Empty, NaturalOrder.Instance).ThenBy(Position)
            : candidates.OrderBy(Position);

        var result = new List<WireRenumber>();
        long n = request.Start;
        foreach (var wire in ordered)
        {
            string number;
            do
            {
                number = request.Prefix + n.ToString(CultureInfo.InvariantCulture);
                n += request.Step;
            }
            while (kept.Contains(number));

            if (!string.Equals(number, wire.Number, StringComparison.Ordinal))
            {
                result.Add(new WireRenumber(wire.Id, wire.Number, number));
            }
        }

        return result;
    }

    private static List<(WireId Id, string Number)> Sequential(List<Wire> ordered, WireNumbering settings)
    {
        var result = new List<(WireId, string)>();
        var n = settings.Start;
        foreach (var wire in ordered)
        {
            result.Add((wire.Id, settings.Prefix + n.ToString(CultureInfo.InvariantCulture)));
            n++;
        }

        return result;
    }

    private static List<(WireId Id, string Number)> PerSheet(ProjectDocument document, List<Wire> ordered, WireNumbering settings)
    {
        var primarySheet = PrimarySheetOf(document);
        var result = new List<(WireId, string)>();
        foreach (var group in ordered.GroupBy(w => primarySheet.TryGetValue(w.Id, out var sheet) ? sheet : (int?)null))
        {
            var n = settings.Start;
            foreach (var wire in group)
            {
                var label = group.Key is { } sheet
                    ? $"{settings.Prefix}{sheet}{n.ToString("D2", CultureInfo.InvariantCulture)}"
                    : $"{settings.Prefix}{n.ToString(CultureInfo.InvariantCulture)}";
                result.Add((wire.Id, label));
                n++;
            }
        }

        return result;
    }

    private static List<(WireId Id, string Number)> BySignal(NetSet nets, List<Wire> ordered, WireNumbering settings)
    {
        var result = new List<(WireId, string)>();
        foreach (var group in ordered.GroupBy(w => nets.TryGetByWire(w.Id)?.SignalName ?? w.Id.ToString()))
        {
            var n = settings.Start;
            foreach (var wire in group)
            {
                result.Add((wire.Id, $"{settings.Prefix}{group.Key}-{n.ToString(CultureInfo.InvariantCulture)}"));
                n++;
            }
        }

        return result;
    }

    private static Dictionary<WireId, int> PrimarySheetOf(ProjectDocument document)
    {
        var result = new Dictionary<WireId, int>();
        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var graphic in sheet.WireGraphics.Values)
            {
                if (!result.TryGetValue(graphic.WireId, out var existing) || sheet.Number < existing)
                {
                    result[graphic.WireId] = sheet.Number;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// The earliest drawn position of every wire with a graphic, in one pass over all graphics
    /// (O(G); scanning every sheet once per wire was O(W x G), ~0.6 s for 5k wires). Same visiting
    /// order and tie rule as before, so the resulting order is unchanged.
    /// </summary>
    private static Dictionary<WireId, (int Sheet, double X, double Y)> EarliestGraphicPositions(ProjectDocument document)
    {
        var result = new Dictionary<WireId, (int Sheet, double X, double Y)>();
        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var graphic in sheet.WireGraphics.Values)
            {
                var point = AnchorPoint(sheet, graphic);
                var candidate = (sheet.Number, point.X, point.Y);
                if (!result.TryGetValue(graphic.WireId, out var best) || IsEarlier(candidate, best))
                {
                    result[graphic.WireId] = candidate;
                }
            }
        }

        return result;
    }

    private static bool IsEarlier((int Sheet, double X, double Y) a, (int Sheet, double X, double Y) b) =>
        a.Sheet != b.Sheet ? a.Sheet < b.Sheet : a.X != b.X ? a.X < b.X : a.Y > b.Y;

    /// <summary>Approximates the drawn position of a wire graphic by its start anchor (no symbol geometry resolution at this stage).</summary>
    private static Point2 AnchorPoint(Sheet sheet, WireGraphic graphic) =>
        graphic.Start switch
        {
            OffSheetAnchor offSheet => offSheet.Position,
            PinGraphicAnchor pin when sheet.Symbols.TryGetValue(pin.Symbol, out var symbol) => symbol.Position,
            _ => Point2.Origin,
        };

    private readonly record struct OrderKey(int SheetNumber, double X, double Y, WireId Id) : IComparable<OrderKey>
    {
        public int CompareTo(OrderKey other)
        {
            var sheet = SheetNumber.CompareTo(other.SheetNumber);
            if (sheet != 0)
            {
                return sheet;
            }

            var x = X.CompareTo(other.X);
            if (x != 0)
            {
                return x;
            }

            var y = other.Y.CompareTo(Y);
            return y != 0 ? y : Id.CompareTo(other.Id);
        }
    }
}
