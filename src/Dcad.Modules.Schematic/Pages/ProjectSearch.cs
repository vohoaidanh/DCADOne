// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// Find and replace across the project (SE-18). <see cref="Find"/> lists what has the text in a device tag or description, a wire
/// number or signal name, a label, or a text on a page, one line each; the lines name the device (<c>K1</c>) or the wire
/// (<c>wire 14</c>) the way the Output panel links them, so a click jumps to it and selects it. <see cref="Replace"/> changes the
/// text of texts and the names of labels and wire signals, as one undo step.
/// </summary>
public static class ProjectSearch
{
    /// <summary>The most lines the Find command shows; it says how many more there are.</summary>
    public const int MaxLines = 50;

    /// <summary>Every line that matches <paramref name="query"/> (not case sensitive), devices first, then wires, labels, texts.</summary>
    public static IReadOnlyList<string> Find(ProjectDocument document, string query)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        var hit = query.Trim();
        bool Has(string? text) => text?.Contains(hit, StringComparison.OrdinalIgnoreCase) == true;
        var lines = new List<string>();
        var pagesOf = document.Sheets.Values.OrderBy(s => s.Number)
            .SelectMany(s => s.Symbols.Values.Select(v => (v.DeviceId, s.Number)))
            .GroupBy(p => p.DeviceId).ToDictionary(g => g.Key, g => string.Join(", ", g.Select(p => p.Number).Distinct()));

        foreach (var device in document.Devices.Values.Where(d => Has(d.Tag) || Has(d.Description)).OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            var where = pagesOf.TryGetValue(device.Id, out var pages) ? $"page {pages}" : "not placed";
            lines.Add(string.IsNullOrWhiteSpace(device.Description) ? $"{device.Tag}: device, {where}" : $"{device.Tag}: device {device.Description}, {where}");
        }

        string Pin(PinRef pin) => document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";
        foreach (var wire in document.Wires.Values.Where(w => Has(w.Number) || Has(w.SignalName)).OrderBy(w => w.Number, StringComparer.Ordinal))
        {
            var signal = string.IsNullOrWhiteSpace(wire.SignalName) ? string.Empty : $" ({wire.SignalName})";
            lines.Add($"wire {wire.Number}: {Pin(wire.A)} to {Pin(wire.B)}{signal}");
        }

        foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Number))
        {
            lines.AddRange(sheet.Labels.Values.Where(l => Has(l.SignalName)).Select(l => $"label {l.SignalName}, page {sheet.Number}"));
            lines.AddRange(sheet.Texts.Values.Where(t => Has(t.Text)).Select(t => $"text \"{t.Text}\", page {sheet.Number}"));
        }

        return lines;
    }

    /// <summary>
    /// The one undo step that changes <paramref name="find"/> to <paramref name="replacement"/> (not case sensitive) in texts, label
    /// names and wire signal names, and how many things it changes; null when nothing has it. A text or label that would be left
    /// empty is kept as it is; a wire's signal name left empty is cleared.
    /// </summary>
    public static (IDocumentCommand Command, int Count)? Replace(ProjectDocument document, string find, string replacement)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(find);
        ArgumentNullException.ThrowIfNull(replacement);
        var commands = new List<IDocumentCommand>();
        string Changed(string text) => text.Replace(find, replacement, StringComparison.OrdinalIgnoreCase);
        bool Has(string? text) => text?.Contains(find, StringComparison.OrdinalIgnoreCase) == true;

        // Something that comes out the same (replacing a word by itself) is not a change.
        foreach (var wire in document.Wires.Values.Where(w => Has(w.SignalName) && Changed(w.SignalName!) != w.SignalName))
        {
            var name = Changed(wire.SignalName!).Trim();
            commands.Add(new UpdateWire(wire with { SignalName = name.Length == 0 ? null : name }));
        }

        foreach (var sheet in document.Sheets.Values)
        {
            foreach (var label in sheet.Labels.Values.Where(l => Has(l.SignalName) && Changed(l.SignalName) != l.SignalName && Changed(l.SignalName).Trim().Length > 0))
            {
                commands.Add(new RemoveLabel(sheet.Id, label.Id));
                commands.Add(new AddLabel(sheet.Id, label with { SignalName = Changed(label.SignalName).Trim() }));
            }

            foreach (var text in sheet.Texts.Values.Where(t => Has(t.Text) && Changed(t.Text) != t.Text && Changed(t.Text).Trim().Length > 0))
            {
                commands.Add(new RemoveText(sheet.Id, text.Id));
                commands.Add(new AddText(sheet.Id, text with { Text = Changed(text.Text) }));
            }
        }

        var count = commands.Count(c => c is UpdateWire or AddLabel or AddText);
        return count == 0 ? null : (new Transaction($"Replace \"{find}\"", commands), count);
    }
}
