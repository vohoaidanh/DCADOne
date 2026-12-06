// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Drawing;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// The named edits of pins, links and property texts (CE-13…CE-15, §5, §6). One pin concept for the user (D-85): the
/// pin tool on an own drawing makes the symbol pin, the part pin and the map entry in one step; a rename follows into
/// the links, every map and an own drawing's pin. Each is one undo step.
/// </summary>
public static class PinEdits
{
    /// <summary>The port new pins go to when none is chosen.</summary>
    public const string DefaultPort = "P";

    /// <summary>The length of a pin's stub (16-drawing-standard §1).</summary>
    public const double StubLength = 2.5;

    /// <summary>The next free number of a port (the highest numeric id + 1, else 1), also free in <paramref name="taken"/>.</summary>
    public static string NextId(Part part, string port, IEnumerable<string>? taken = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        var used = new HashSet<string>(part.ConnectionPoints.FirstOrDefault(p => p.Id == port)?.Pins.Select(p => p.Id) ?? [], StringComparer.Ordinal);
        used.UnionWith(taken ?? []);
        var next = used.Select(id => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        while (used.Contains(next.ToString(CultureInfo.InvariantCulture)))
        {
            next++;
        }

        return next.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The way a new pin points: away from the drawing's centre along the larger offset, left when there is
    /// nothing drawn (CE-13).</summary>
    public static Direction OutwardAt(LibrarySymbol symbol, Point2 at)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var points = symbol.Graphics.Where(g => g.Pin is null).SelectMany(PrimitiveGeometry.PointsOf).ToList();
        if (points.Count == 0)
        {
            return Direction.Left;
        }

        var centre = new Point2((points.Min(p => p.X) + points.Max(p => p.X)) / 2, (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2);
        var (dx, dy) = (at.X - centre.X, at.Y - centre.Y);
        return Math.Abs(dx) >= Math.Abs(dy) ? dx >= 0 ? Direction.Right : Direction.Left : dy >= 0 ? Direction.Up : Direction.Down;
    }

    /// <summary>The pin tool (N) on an own drawing: a connection point, its stub toward the body, the part pin with the
    /// same designation in <paramref name="port"/> and the identity map entry - one step "Add pin 3".</summary>
    public static IPartEdit PlacePin(string role, LibrarySymbol basis, Point2 at, Direction outward, string port = DefaultPort, bool stub = true) =>
        PlacePins(role, basis, [(at, outward)], port, stub);

    /// <summary>Pin row (Shift+N): <paramref name="count"/> pins from <paramref name="first"/>, <paramref name="pitch"/>
    /// apart across the way they point (left / right pins go down, up / down pins go right).</summary>
    public static IPartEdit PlacePinRow(string role, LibrarySymbol basis, Point2 first, Direction outward, int count, double pitch = 5, string port = DefaultPort)
    {
        var step = outward is Direction.Left or Direction.Right ? new Point2(0, -pitch) : new Point2(pitch, 0);
        var places = Enumerable.Range(0, Math.Clamp(count, 1, 200)).Select(i => (first + new Point2(step.X * i, step.Y * i), outward)).ToList();
        return PlacePins(role, basis, places, port, stub: true);
    }

    private static ComponentEdit PlacePins(string role, LibrarySymbol basis, List<(Point2 At, Direction Outward)> places, string port, bool stub)
    {
        ArgumentNullException.ThrowIfNull(basis);
        return new ComponentEdit(Describe(places.Count), d =>
        {
            var symbol = d.Symbols.TryGetValue(basis.Id, out var own) ? own : basis;
            var part = WithPort(d.Part, port);
            if (part.Functions.FirstOrDefault(m => m.Id == role) is not { } map)
            {
                return d;
            }

            var pins = symbol.Pins.ToList();
            var graphics = symbol.Graphics.ToList();
            var pinMap = map.Points;
            foreach (var (at, outward) in places)
            {
                if (pins.Any(p => p.Position == at))
                {
                    continue; // one connection point per place
                }

                var id = NextId(part, port, pins.Select(p => p.Id));
                pins.Add(new LibrarySymbolPin(id, at, outward));
                if (stub)
                {
                    var inward = Inward(outward);
                    graphics.Add(new LinePrimitive(at, at + new Point2(inward.X * StubLength, inward.Y * StubLength)) { Pin = id });
                }

                part = part with { ConnectionPoints = [.. part.ConnectionPoints.Select(p => p.Id == port ? p with { Pins = [.. p.Pins, new PinDef { Id = id }] } : p)] };
                pinMap = pinMap.SetItem(id, new LocalPinRef(port, id));
            }

            var next = d.WithSymbol(symbol with { Pins = [.. pins], Graphics = [.. graphics] }).WithPart(part);
            return FunctionEdits.WithMap(next, map with { Points = pinMap });
        });

        static string Describe(int count) => count == 1 ? LibraryStrings.StepAddPin : LibraryStrings.Format(LibraryStrings.StepAddPins, count);
    }

    /// <summary>
    /// D-98: a part pin dragged from the pin grid onto a drawing - a connection point at <paramref name="at"/> drawn as
    /// that pin (named like it when the name is free in the symbol), with its stub, in one step. Nothing when the drawing
    /// already draws it or a point is already there.
    /// </summary>
    public static IPartEdit PlaceExistingPin(string role, LibrarySymbol basis, LocalPinRef partPin, Point2 at, Direction outward)
    {
        ArgumentNullException.ThrowIfNull(basis);
        return new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepPlacePartPin, partPin.Pin), d =>
        {
            var symbol = d.Symbols.TryGetValue(basis.Id, out var own) ? own : basis;
            if (d.Part.Functions.FirstOrDefault(m => m.Id == role) is not { } map
                || map.Points.Values.Contains(partPin) || symbol.Pins.Any(p => p.Position == at)
                || !d.Part.ConnectionPoints.Any(p => p.Id == partPin.Port && p.Pins.Any(x => x.Id == partPin.Pin)))
            {
                return d;
            }

            var id = partPin.Pin;
            for (var n = 2; symbol.Pins.Any(p => p.Id == id); n++)
            {
                id = $"{partPin.Pin}_{n}";
            }

            var inward = Inward(outward);
            var drawn = symbol with
            {
                Pins = [.. symbol.Pins, new LibrarySymbolPin(id, at, outward)],
                Graphics = [.. symbol.Graphics, new LinePrimitive(at, at + new Point2(inward.X * StubLength, inward.Y * StubLength)) { Pin = id }],
            };
            return FunctionEdits.WithMap(d.WithSymbol(drawn), map with { Points = map.Points.SetItem(id, partPin) });
        });
    }

    /// <summary>Mapping by clicking (CE-13): the symbol pin of <paramref name="role"/> is drawn as
    /// <paramref name="partPin"/> (null = left out); a pin that does not exist yet is made in its port.</summary>
    public static IPartEdit MapPin(string role, string symbolPin, LocalPinRef? partPin) =>
        new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepMapPin, symbolPin, partPin?.Pin ?? "–"), d =>
        {
            if (d.Part.Functions.FirstOrDefault(m => m.Id == role) is not { } map)
            {
                return d;
            }

            var part = d.Part;
            if (partPin is { } target && !part.ConnectionPoints.Any(p => p.Id == target.Port && p.Pins.Any(x => x.Id == target.Pin)))
            {
                part = WithPort(part, target.Port);
                part = part with { ConnectionPoints = [.. part.ConnectionPoints.Select(p => p.Id == target.Port ? p with { Pins = [.. p.Pins, new PinDef { Id = target.Pin }] } : p)] };
            }

            var pinMap = partPin is { } to ? map.Points.SetItem(symbolPin, to) : map.Points.Remove(symbolPin);
            return FunctionEdits.WithMap(d.WithPart(part), map with { Points = pinMap });
        });

    /// <summary>A pin's new designation (§5, CE-13): the part pin, the links and every map follow; an own drawing that
    /// draws it under the same name renames its symbol pin and the graphics bound to it. Null when the name is empty or
    /// taken in the port.</summary>
    public static IPartEdit? Rename(Part part, LocalPinRef pin, string newId)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(newId);
        var name = newId.Trim();
        if (name.Length == 0 || name == pin.Pin || part.ConnectionPoints.FirstOrDefault(p => p.Id == pin.Port) is not { } port
            || port.Pins.Any(p => p.Id == name) || port.Pins.All(p => p.Id != pin.Pin))
        {
            return null;
        }

        var renamed = new LocalPinRef(pin.Port, name);
        return new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepRenamePin, pin.Pin, name), d =>
        {
            LocalPinRef Follow(LocalPinRef p) => p == pin ? renamed : p;
            var symbols = d.Symbols;
            var renamedIn = new HashSet<SymbolRef>();
            var maps = new List<PartFunction>();
            foreach (var map in d.Part.Functions)
            {
                var pinMap = map.Points.UpdateAll(Follow);
                if (d.Symbols.TryGetValue(map.Symbol, out var own) && pinMap.TryGetValue(pin.Pin, out var drawn) && drawn == renamed
                    && own.Pins.All(p => p.Id != name))
                {
                    if (renamedIn.Add(own.Id))
                    {
                        symbols = symbols.SetItem(own.Id, own with
                        {
                            Pins = [.. own.Pins.Select(p => p.Id == pin.Pin ? p with { Id = name } : p)],
                            Graphics = [.. own.Graphics.Select(g => g.Pin == pin.Pin ? g with { Pin = name } : g)],
                        });
                    }

                    pinMap = pinMap.Remove(pin.Pin).SetItem(name, renamed);
                }

                maps.Add(map with { Points = pinMap });
            }

            var next = d.Part with
            {
                ConnectionPoints = [.. d.Part.ConnectionPoints.Select(p => p.Id != pin.Port ? p : p with { Pins = [.. p.Pins.Select(x => x.Id == pin.Pin ? x with { Id = name } : x)] })],
                InternalLinks = [.. d.Part.InternalLinks.Select(l => l with { A = Follow(l.A), B = Follow(l.B) })],
                Functions = [.. maps],
            };
            return (d with { Symbols = symbols }).WithPart(next);
        });
    }

    /// <summary>Pins added after the last of a port (§5 *Add pins…*), skipping ids the port has.</summary>
    public static IPartEdit AddPins(string port, IReadOnlyList<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepAddPins, ids.Count), p =>
        {
            var part = WithPort(p, port);
            var have = part.ConnectionPoints.First(x => x.Id == port).Pins.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
            var fresh = ids.Where(id => id.Length > 0 && have.Add(id)).Select(id => new PinDef { Id = id }).ToList();
            return part with { ConnectionPoints = [.. part.ConnectionPoints.Select(x => x.Id == port ? x with { Pins = [.. x.Pins, .. fresh] } : x)] };
        });
    }

    /// <summary>Del in the pin table: the pins go with their links and map entries (a shared drawing then shows ?).</summary>
    public static IPartEdit Delete(IReadOnlyCollection<LocalPinRef> pins)
    {
        ArgumentNullException.ThrowIfNull(pins);
        var gone = pins.ToHashSet();
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepDeletePins, gone.Count), p => p with
        {
            ConnectionPoints = [.. p.ConnectionPoints.Select(port => port with { Pins = [.. port.Pins.Where(x => !gone.Contains(new LocalPinRef(port.Id, x.Id)))] })],
            InternalLinks = [.. p.InternalLinks.Where(l => !gone.Contains(l.A) && !gone.Contains(l.B))],
            Functions = [.. p.Functions.Select(m => m with { Points = m.Points.RemoveWhere(kv => gone.Contains(kv.Value)) })],
        });
    }

    /// <summary>
    /// Paste into the pin table (§5, K-04): tab-separated rows of Pin, Name, Function, Max current (A), CSA (mm²), I/O
    /// kind, Channel name (CR-15) - only the first column is needed; an I/O cell of <c>-</c> clears the channel. A pin the port has is updated, a new one is added last. Every cell is checked first:
    /// one bad cell applies nothing and is named (as the Devices table does).
    /// </summary>
    public static (IPartEdit? Edit, string? Error) Paste(string port, string text, Func<string, PinFunction?> function)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(function);
        var rows = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Where(r => r.Trim().Length > 0).Select(r => r.Split('\t')).ToList();
        if (rows.Count == 0)
        {
            return (null, LibraryStrings.PasteNothing);
        }

        var pins = new List<(string Id, string? Name, PinFunction? Function, double? Max, double? Csa, string? Io, string? Channel)>();
        for (var i = 0; i < rows.Count; i++)
        {
            var cells = rows[i].Select(c => c.Trim()).ToArray();
            string? Cell(int column) => column < cells.Length && cells[column].Length > 0 ? cells[column] : null;
            if (Cell(0) is not { } id)
            {
                return (null, LibraryStrings.Format(LibraryStrings.PasteBadCell, i + 1, LibraryStrings.PinColumn));
            }

            PinFunction? pinFunction = null;
            if (Cell(2) is { } f && (pinFunction = function(f)) is null)
            {
                return (null, LibraryStrings.Format(LibraryStrings.PasteBadCell, i + 1, LibraryStrings.ColFunction));
            }

            if (!Number(Cell(3), out var max))
            {
                return (null, LibraryStrings.Format(LibraryStrings.PasteBadCell, i + 1, LibraryStrings.PinMaxColumn));
            }

            if (!Number(Cell(4), out var csa))
            {
                return (null, LibraryStrings.Format(LibraryStrings.PasteBadCell, i + 1, LibraryStrings.ColCsa));
            }

            if (Cell(5) is { } io && io != "-" && IoKinds.Parse(io) is null)
            {
                return (null, LibraryStrings.Format(LibraryStrings.PasteBadCell, i + 1, LibraryStrings.ColIo));
            }

            pins.Add((id, Cell(1), pinFunction, max, csa, Cell(5), Cell(6)));
        }

        var edit = new PartEdit(LibraryStrings.Format(LibraryStrings.StepPastePins, pins.Count), p =>
        {
            var part = WithPort(p, port);
            var list = part.ConnectionPoints.First(x => x.Id == port).Pins.ToList();
            foreach (var (id, name, pinFunction, max, csa, io, channel) in pins)
            {
                var at = list.FindIndex(x => x.Id == id);
                var pin = at >= 0 ? list[at] : new PinDef { Id = id };
                pin = WithChannel(pin with
                {
                    Name = name ?? pin.Name,
                    Function = pinFunction ?? pin.Function,
                    MaxCurrentA = max ?? pin.MaxCurrentA,
                    RecommendedCsaMm2 = csa ?? pin.RecommendedCsaMm2,
                }, io, channel);
                if (at >= 0)
                {
                    list[at] = pin;
                }
                else
                {
                    list.Add(pin);
                }
            }

            return part with { ConnectionPoints = [.. part.ConnectionPoints.Select(x => x.Id == port ? x with { Pins = [.. list] } : x)] };
        });
        return (edit, null);

        static bool Number(string? cell, out double? value)
        {
            value = null;
            if (cell is null)
            {
                return true;
            }

            if (double.TryParse(cell.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n >= 0)
            {
                value = n;
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// CR-15: the pin's I/O channel from a kind cell and a channel cell. A kind sets it (the other channel data kept); <c>-</c>
    /// clears it; a channel name alone renames the pin's channel, or is a channel of kind Other when it has none.
    /// </summary>
    public static PinDef WithChannel(PinDef pin, string? kind, string? channel)
    {
        ArgumentNullException.ThrowIfNull(pin);
        if (kind == "-")
        {
            return pin with { Io = null };
        }

        if (kind is not null && IoKinds.Parse(kind) is { } k)
        {
            var io = pin.Io is { } held ? held with { Kind = k } : new IoChannel { Kind = k };
            return pin with { Io = channel is null ? io : io with { ChannelName = channel } };
        }

        return channel is null ? pin : pin with { Io = (pin.Io ?? new IoChannel { Kind = IoKind.Other }) with { ChannelName = channel } };
    }

    /// <summary>Rename in bulk (§5): every pin whose id holds <paramref name="find"/> takes it replaced, in one step; a
    /// rename that would give a taken id is skipped.</summary>
    public static IPartEdit RenameAll(string find, string replace) =>
        new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepRenamePins, find, replace), d =>
        {
            if (find.Length == 0)
            {
                return d;
            }

            var pins = d.Part.ConnectionPoints.SelectMany(port => port.Pins.Where(x => x.Id.Contains(find, StringComparison.Ordinal)).Select(x => new LocalPinRef(port.Id, x.Id))).ToList();
            foreach (var pin in pins)
            {
                if (Rename(d.Part, pin, pin.Pin.Replace(find, replace, StringComparison.Ordinal)) is { } rename)
                {
                    d = rename.Apply(d);
                }
            }

            return d;
        });

    /// <summary>The ids of a pattern (§5): <c>{n}</c> a number from <paramref name="first"/>, <c>{a}</c> a letter A, B…;
    /// <c>A{n}</c> gives A1, A2…; <c>1..24</c> alone gives 1 to 24. Null when the pattern varies nothing.</summary>
    public static IReadOnlyList<string>? Pattern(string pattern, int count, int first = 1)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var text = pattern.Trim();
        var range = text.Split("..", StringSplitOptions.TrimEntries);
        if (range.Length == 2 && int.TryParse(range[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var from)
            && int.TryParse(range[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var to) && to >= from && to - from < 1000)
        {
            return [.. Enumerable.Range(from, to - from + 1).Select(i => i.ToString(CultureInfo.InvariantCulture))];
        }

        if (!text.Contains("{n}", StringComparison.Ordinal) && !text.Contains("{a}", StringComparison.Ordinal))
        {
            return null;
        }

        return [.. Enumerable.Range(0, Math.Clamp(count, 1, 1000)).Select(i => text
            .Replace("{n}", (first + i).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{a}", Letters(i), StringComparison.Ordinal))];
    }

    /// <summary>The Link tool and the Links tab (CE-15, §6): a link between two pins of the part.</summary>
    public static IPartEdit Link(LocalPinRef a, LocalPinRef b, InternalLinkKind kind) =>
        new PartEdit(LibraryStrings.Format(LibraryStrings.StepLink, a.Pin, b.Pin), p =>
            a == b || p.InternalLinks.Any(l => (l.A == a && l.B == b) || (l.A == b && l.B == a))
                ? p
                : p with { InternalLinks = [.. p.InternalLinks, new InternalLink(a, b, kind)] });

    public static IPartEdit LinkKind(int index, InternalLinkKind kind) =>
        new PartEdit(LibraryStrings.Format(LibraryStrings.StepLinkKind, index + 1), p =>
            index < 0 || index >= p.InternalLinks.Count ? p : p with { InternalLinks = [.. p.InternalLinks.Select((l, i) => i == index ? l with { Kind = kind } : l)] });

    public static IPartEdit RemoveLink(int index) =>
        new PartEdit(LibraryStrings.Format(LibraryStrings.StepRemoveLink, index + 1), p =>
            index < 0 || index >= p.InternalLinks.Count ? p : p with { InternalLinks = [.. p.InternalLinks.Where((_, i) => i != index)] });

    /// <summary>Property text tool (K, CE-14): the anchor <paramref name="name"/> at <paramref name="at"/> (it moves when
    /// already placed - one per name).</summary>
    public static IPartEdit PlaceText(LibrarySymbol basis, string name, Point2 at) =>
        FunctionEdits.ChangeSymbol(LibraryStrings.Format(LibraryStrings.StepPlaceText, name), basis, s => s with
        {
            Anchors = [.. s.Anchors.Where(a => a.Name != name), new SymbolAnchor(name, at)],
        });

    /// <summary>A part with a port of that id (a connector port when it has to be made).</summary>
    internal static Part WithPort(Part part, string port) =>
        part.ConnectionPoints.Any(p => p.Id == port) ? part : part with { ConnectionPoints = [.. part.ConnectionPoints, new PortDef { Id = port, Kind = PortKind.Connector }] };

    private static Point2 Inward(Direction outward) => outward switch
    {
        Direction.Left => new Point2(1, 0),
        Direction.Right => new Point2(-1, 0),
        Direction.Up => new Point2(0, -1),
        _ => new Point2(0, 1),
    };

    private static string Letters(int index)
    {
        var text = string.Empty;
        for (var i = index; i >= 0; i = (i / 26) - 1)
        {
            text = (char)('A' + (i % 26)) + text;
        }

        return text;
    }
}
