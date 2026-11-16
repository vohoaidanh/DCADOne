// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>What a search found (SE-18, DP-G3): a device, a wire, a label or a text, the page it is on (labels and texts;
/// a device's first page), and the line that names it.</summary>
public sealed record SearchHit(string Kind, EntityRef Item, SheetId? Sheet, int? Page, string Text);

/// <summary>One change a replace would make (DP-G3 *Find and replace*): what has the text, and its text before and after.</summary>
public sealed record ReplaceMatch(SearchHit Hit, string Before, string After);

/// <summary>
/// Find and replace across the project (SE-18). <see cref="Hits"/> lists what has the text in a device tag or description, a
/// wire number or signal name, a label, or a text on a page; <see cref="Find"/> gives them as lines that name the device
/// (<c>K1</c>) or the wire (<c>wire 14</c>) the way the Output panel links them. <see cref="Matches"/> / <see cref="Replace"/>
/// change the text of texts and the names of labels and wire signals, as one undo step.
/// </summary>
public static class ProjectSearch
{
    /// <summary>The most lines the Find command shows; it says how many more there are.</summary>
    public const int MaxLines = 50;

    /// <summary>Every line that matches <paramref name="query"/> (not case sensitive), devices first, then wires, labels, texts.</summary>
    public static IReadOnlyList<string> Find(ProjectDocument document, string query) => [.. Hits(document, query).Select(h => h.Text)];

    /// <summary>Everything that has <paramref name="query"/> (not case sensitive), devices first, then wires, labels, texts.</summary>
    public static IReadOnlyList<SearchHit> Hits(ProjectDocument document, string query)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        var hit = query.Trim();
        bool Has(string? text) => text?.Contains(hit, StringComparison.OrdinalIgnoreCase) == true;
        var hits = new List<SearchHit>();
        var pagesOf = document.Sheets.Values.OrderBy(s => s.Number)
            .SelectMany(s => s.Symbols.Values.Select(v => (v.DeviceId, Sheet: s)))
            .GroupBy(p => p.DeviceId).ToDictionary(g => g.Key, g => g.Select(p => p.Sheet).DistinctBy(s => s.Id).ToList());

        foreach (var device in document.Devices.Values.Where(d => Has(d.Tag) || Has(d.Description)).OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            var sheets = pagesOf.GetValueOrDefault(device.Id) ?? [];
            var where = sheets.Count > 0 ? $"page {string.Join(", ", sheets.Select(s => s.Number))}" : "not placed";
            var text = string.IsNullOrWhiteSpace(device.Description) ? $"{device.Tag}: device, {where}" : $"{device.Tag}: device {device.Description}, {where}";
            hits.Add(new SearchHit(EntityKind.Device, EntityRef.Of(device.Id), sheets.FirstOrDefault()?.Id, sheets.FirstOrDefault()?.Number, text));
        }

        string Pin(PinRef pin) => document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";
        foreach (var wire in document.Wires.Values.Where(w => Has(w.Number) || Has(w.SignalName)).OrderBy(w => w.Number, StringComparer.Ordinal))
        {
            var signal = string.IsNullOrWhiteSpace(wire.SignalName) ? string.Empty : $" ({wire.SignalName})";
            var drawn = document.Sheets.Values.OrderBy(s => s.Number).FirstOrDefault(s => s.WireGraphics.Values.Any(g => g.WireId == wire.Id));
            hits.Add(new SearchHit(EntityKind.Wire, EntityRef.Of(wire.Id), drawn?.Id, drawn?.Number, $"wire {wire.Number}: {Pin(wire.A)} to {Pin(wire.B)}{signal}"));
        }

        foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Number))
        {
            hits.AddRange(sheet.Labels.Values.Where(l => Has(l.SignalName))
                .Select(l => new SearchHit(EntityKind.Label, EntityRef.Of(l.Id), sheet.Id, sheet.Number, $"label {l.SignalName}, page {sheet.Number}")));
            hits.AddRange(sheet.Texts.Values.Where(t => Has(t.Text))
                .Select(t => new SearchHit(EntityKind.Text, EntityRef.Of(t.Id), sheet.Id, sheet.Number, $"text \"{t.Text}\", page {sheet.Number}")));
        }

        return hits;
    }

    /// <summary>
    /// What changing <paramref name="find"/> to <paramref name="replacement"/> would change in texts, label names and wire
    /// signal names - on <paramref name="onPage"/> only, or the whole project when null. A text or label that would be left
    /// empty is not listed; a wire's signal name left empty is cleared. Something that comes out the same is not a change.
    /// </summary>
    public static IReadOnlyList<ReplaceMatch> Matches(ProjectDocument document, string find, string replacement, bool matchCase = false, SheetId? onPage = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(find);
        ArgumentNullException.ThrowIfNull(replacement);
        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        string Changed(string text) => text.Replace(find, replacement, comparison);
        bool Changes(string? text) => text?.Contains(find, comparison) == true && Changed(text) != text;
        var matches = new List<ReplaceMatch>();

        var sheets = document.Sheets.Values.Where(s => onPage is null || s.Id == onPage).OrderBy(s => s.Number).ToList();
        var wiresHere = onPage is null ? null : sheets.SelectMany(s => s.WireGraphics.Values.Select(g => g.WireId)).ToHashSet();
        foreach (var wire in document.Wires.Values.Where(w => Changes(w.SignalName) && (wiresHere is null || wiresHere.Contains(w.Id))).OrderBy(w => w.Number, StringComparer.Ordinal))
        {
            var hit = new SearchHit(EntityKind.Wire, EntityRef.Of(wire.Id), null, null, $"wire {wire.Number}");
            matches.Add(new ReplaceMatch(hit, wire.SignalName!, Changed(wire.SignalName!).Trim()));
        }

        foreach (var sheet in sheets)
        {
            matches.AddRange(sheet.Labels.Values.Where(l => Changes(l.SignalName) && Changed(l.SignalName).Trim().Length > 0)
                .Select(l => new ReplaceMatch(new SearchHit(EntityKind.Label, EntityRef.Of(l.Id), sheet.Id, sheet.Number, $"label, page {sheet.Number}"), l.SignalName, Changed(l.SignalName).Trim())));
            matches.AddRange(sheet.Texts.Values.Where(t => Changes(t.Text) && Changed(t.Text).Trim().Length > 0)
                .Select(t => new ReplaceMatch(new SearchHit(EntityKind.Text, EntityRef.Of(t.Id), sheet.Id, sheet.Number, $"text, page {sheet.Number}"), t.Text, Changed(t.Text))));
        }

        return matches;
    }

    /// <summary>The one undo step that applies <paramref name="matches"/> (from <see cref="Matches"/>); null when there is none.</summary>
    public static IDocumentCommand? Apply(ProjectDocument document, IReadOnlyList<ReplaceMatch> matches, string find)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(matches);
        var commands = new List<IDocumentCommand>();
        foreach (var match in matches)
        {
            switch (match.Hit.Kind)
            {
                case EntityKind.Wire when document.Wires.TryGetValue(new WireId(match.Hit.Item.Id), out var wire):
                    commands.Add(new UpdateWire(wire with { SignalName = match.After.Length == 0 ? null : match.After }));
                    break;
                case EntityKind.Label when match.Hit.Sheet is { } sheet && document.Sheets[sheet].Labels.TryGetValue(new SignalLabelId(match.Hit.Item.Id), out var label):
                    commands.Add(new UpdateLabel(sheet, label with { SignalName = match.After }));
                    break;
                case EntityKind.Text when match.Hit.Sheet is { } sheet && document.Sheets[sheet].Texts.TryGetValue(new TextNoteId(match.Hit.Item.Id), out var text):
                    commands.Add(new UpdateText(sheet, text with { Text = match.After }));
                    break;
            }
        }

        return commands.Count == 0 ? null : new Transaction(SchematicStrings.Format(SchematicStrings.UndoReplace, find), commands);
    }

    /// <summary>
    /// The one undo step that changes <paramref name="find"/> to <paramref name="replacement"/> (not case sensitive) in texts, label
    /// names and wire signal names across the project, and how many things it changes; null when nothing has it.
    /// </summary>
    public static (IDocumentCommand Command, int Count)? Replace(ProjectDocument document, string find, string replacement)
    {
        var matches = Matches(document, find, replacement);
        return Apply(document, matches, find) is { } command ? (command, matches.Count) : null;
    }
}
