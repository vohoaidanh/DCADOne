// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>Whether a point of the function type is in the drawing (CR-52 b).</summary>
public enum SymbolPointState
{
    Placed,

    /// <summary>The type needs it and the drawing does not have it yet.</summary>
    Missing,

    /// <summary>The type lets it be left out, and it is not drawn.</summary>
    Optional,

    /// <summary>Drawn, but not a point of the type.</summary>
    Extra,
}

public sealed record SymbolPoint(string Name, SymbolPointState State);

/// <summary>
/// CR-52 b: the points a symbol's function type has against the pins drawn (ADR 0023 §2: a symbol's pins are its type's
/// points, by name). The one place that says what is missing, what the pin tool places next, and how pins take a type's names.
/// </summary>
public static class SymbolPoints
{
    /// <summary>The type's points in its order, then what is drawn beyond them. A dynamic type (and one no library has) takes the
    /// pins as they are, with the numbers up to its least count.</summary>
    public static IReadOnlyList<SymbolPoint> Of(LibrarySymbol symbol, FunctionDefinition? type)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var drawn = symbol.Pins.Select(p => p.Id).ToList();
        if (type is null || type.IsDynamic)
        {
            var missing = new List<string>();
            while (drawn.Count + missing.Count < (type?.MinPoints ?? 1))
            {
                missing.Add(NextNumber(drawn.Concat(missing)));
            }

            return [.. drawn.Select(p => new SymbolPoint(p, SymbolPointState.Placed)), .. missing.Select(p => new SymbolPoint(p, SymbolPointState.Missing))];
        }

        return
        [
            .. type.Points.Select(p => new SymbolPoint(p, drawn.Contains(p) ? SymbolPointState.Placed
                : type.Optional.Contains(p) ? SymbolPointState.Optional : SymbolPointState.Missing)),
            .. drawn.Where(p => !type.Points.Contains(p)).Select(p => new SymbolPoint(p, SymbolPointState.Extra)),
        ];
    }

    /// <summary>The point the pin tool places next: one the type needs, else one it may have, else the next number of a dynamic
    /// type; null when the type has no more.</summary>
    public static string? Next(LibrarySymbol symbol, FunctionDefinition? type)
    {
        var points = Of(symbol, type);
        return points.FirstOrDefault(p => p.State == SymbolPointState.Missing)?.Name
            ?? points.FirstOrDefault(p => p.State == SymbolPointState.Optional)?.Name
            ?? (type is null || type.IsDynamic ? NextNumber(symbol.Pins.Select(p => p.Id)) : null);
    }

    /// <summary>The next <paramref name="count"/> points to place (a pin row), fewer when the type has no more.</summary>
    public static IReadOnlyList<(string Name, bool Optional)> NextMany(LibrarySymbol symbol, FunctionDefinition? type, int count)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var names = new List<(string, bool)>();
        var at = symbol;
        while (names.Count < count && Next(at, type) is { } name)
        {
            names.Add((name, type?.Optional.Contains(name) == true));
            at = at with { Pins = [.. at.Pins, new LibrarySymbolPin(name, default, default)] };
        }

        return names;
    }

    /// <summary>The symbol as one of <paramref name="type"/>: pins that are none of its points take, in order, the names of the
    /// points not drawn yet. A pin there is no point left for keeps its name.</summary>
    public static LibrarySymbol Fitted(LibrarySymbol symbol, FunctionDefinition type)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(type);
        var next = symbol with { Function = type.Id == FunctionTypes.BlackBox ? null : type.Id };
        if (type.IsDynamic)
        {
            return next with { Pins = [.. next.Pins.Select(p => p with { Optional = false })] };
        }

        var free = new Queue<string>(type.Points.Where(p => symbol.Pins.All(x => x.Id != p)));
        var names = symbol.Pins.ToDictionary(p => p.Id, p => type.Points.Contains(p.Id) || free.Count == 0 ? p.Id : free.Dequeue(), StringComparer.Ordinal);
        return Renamed(next, names) is var renamed
            ? renamed with { Pins = [.. renamed.Pins.Select(p => p with { Optional = type.Optional.Contains(p.Id) })] }
            : next;
    }

    /// <summary>The pins by new names, each one's stub and label with it.</summary>
    internal static LibrarySymbol Renamed(LibrarySymbol symbol, IReadOnlyDictionary<string, string> names) => symbol with
    {
        Pins = [.. symbol.Pins.Select(p => names.TryGetValue(p.Id, out var name) ? p with { Id = name } : p)],
        Graphics = [.. symbol.Graphics.Select(g => g.Pin is { } pin && names.TryGetValue(pin, out var name) ? g with { Pin = name } : g)],
    };

    private static string NextNumber(IEnumerable<string> taken)
    {
        var used = taken.ToHashSet(StringComparer.Ordinal);
        var next = used.Select(id => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        return next.ToString(CultureInfo.InvariantCulture);
    }
}
