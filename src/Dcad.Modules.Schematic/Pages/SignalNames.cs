// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// CR-32: a wire's signal name and the labels that show it are one thing. The name lives on the wire
/// (<see cref="Wire.SignalName"/>); a label attached to the wire is where it is drawn on a page. Every edit of a signal name -
/// Properties, the Wires table, a label renamed, LABEL, SIGNALNAME - goes through <see cref="Set"/>, so the wire, its labels
/// and the drawing never say different things; the last label of a wire deleted takes the name away (<see cref="AfterLabelsRemoved"/>).
/// </summary>
public static class SignalNames
{
    /// <summary>How far above (or beside) the wire a label drawn for it sits, in mm.</summary>
    private const double OffsetMm = 0.6;

    /// <summary>The name as stored: trimmed, null for nothing.</summary>
    public static string? Clean(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    /// <summary>
    /// The commands that give <paramref name="wires"/> the signal name <paramref name="name"/> (null or blank = none): each wire
    /// takes it, its labels are renamed (or removed when the name goes), and a page that draws one of the wires with no label of
    /// it gets one beside the wire's longest leg. <paramref name="placed"/> is a label the user puts down at a point of their
    /// choice (LABEL); that page then needs no other.
    /// </summary>
    public static List<IDocumentCommand> Set(ProjectDocument document, IPartCatalog parts, IEnumerable<WireId> wires, string? name, (SheetId Sheet, SignalLabel Label)? placed = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(wires);
        var signal = Clean(name);
        var named = wires.Where(document.Wires.ContainsKey).ToHashSet();
        var commands = new List<IDocumentCommand>();
        foreach (var id in named.Order())
        {
            if (document.Wires[id] is var wire && wire.SignalName != signal)
            {
                commands.Add(new UpdateWire(wire with { SignalName = signal }));
            }
        }

        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var label in sheet.Labels.Values.Where(l => l.AttachedWireId is { } on && named.Contains(on)))
            {
                if (signal is null)
                {
                    commands.Add(new RemoveLabel(sheet.Id, label.Id));
                }
                else if (label.SignalName != signal)
                {
                    commands.Add(new UpdateLabel(sheet.Id, label with { SignalName = signal }));
                }
            }
        }

        if (signal is null)
        {
            return commands;
        }

        if (placed is { } put)
        {
            commands.Add(new AddLabel(put.Sheet, put.Label with { SignalName = signal }));
        }

        foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Number))
        {
            var unlabelled = named.Order()
                .Where(w => sheet.WireGraphics.Values.Any(g => g.WireId == w) && !sheet.Labels.Values.Any(l => l.AttachedWireId == w))
                .Where(w => placed is not { } p || p.Sheet != sheet.Id || p.Label.AttachedWireId != w)
                .ToList();
            if (unlabelled.Count == 0)
            {
                continue;
            }

            var scene = SceneBuilder.Build(sheet, document, parts);
            foreach (var wire in unlabelled)
            {
                if (Beside(scene, wire) is { } spot)
                {
                    commands.Add(new AddLabel(sheet.Id, new SignalLabel
                    {
                        Id = SignalLabelId.New(),
                        SignalName = signal,
                        Position = spot.Position,
                        AttachedWireId = wire,
                        Rotation = spot.Rotation,
                    }));
                }
            }
        }

        return commands;
    }

    /// <summary>The commands that follow labels being deleted: a wire left with no label anywhere loses its signal name, so a
    /// name is never there without being drawn. <paramref name="deletedWires"/> go anyway and need nothing.</summary>
    public static List<IDocumentCommand> AfterLabelsRemoved(ProjectDocument document, IReadOnlyCollection<SignalLabelId> removed, IReadOnlySet<WireId>? deletedWires = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(removed);
        var gone = removed.ToHashSet();
        var labels = document.Sheets.Values.SelectMany(s => s.Labels.Values).ToList();
        return [.. labels.Where(l => gone.Contains(l.Id)).Select(l => l.AttachedWireId).OfType<WireId>().Distinct().Order()
            .Where(w => deletedWires?.Contains(w) != true && document.Wires.TryGetValue(w, out var wire) && wire.SignalName is not null)
            .Where(w => !labels.Any(l => l.AttachedWireId == w && !gone.Contains(l.Id)))
            .Select(IDocumentCommand (w) => new UpdateWire(document.Wires[w] with { SignalName = null }))];
    }

    /// <summary>Where a label for <paramref name="wire"/> goes on a page: over a quarter of its longest leg (the wire number takes
    /// the middle), turned along a vertical one.</summary>
    private static (Point2 Position, Rotation Rotation)? Beside(Scene scene, WireId wire)
    {
        var drawn = scene.ItemsOf(EntityRef.Of(wire)).OfType<WireRenderItem>().FirstOrDefault();
        if (drawn is not { Points.Count: >= 2 } item)
        {
            return null;
        }

        var points = item.Points;
        var (from, to) = (points[0], points[1]);
        for (var i = 1; i + 1 < points.Count; i++)
        {
            if (Length(points[i], points[i + 1]) > Length(from, to))
            {
                (from, to) = (points[i], points[i + 1]);
            }
        }

        var at = new Point2(from.X + ((to.X - from.X) / 4), from.Y + ((to.Y - from.Y) / 4));
        return Math.Abs(to.X - from.X) >= Math.Abs(to.Y - from.Y)
            ? (new Point2(at.X, at.Y - OffsetMm), Rotation.R0)
            : (new Point2(at.X - OffsetMm, at.Y), Rotation.R90);
    }

    private static double Length(Point2 a, Point2 b) => Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y);
}
