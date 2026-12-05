// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>What a save will do beyond the part itself (CE §10, K-06): one line each, shown before it is done.</summary>
public sealed record SavePreview(IReadOnlyList<string> Lines);

/// <summary>
/// The save preview step (D-79, K-06, D-86): pins renamed or removed against the part as saved (for the project: as the
/// project holds it), the devices of the open project that use it and the wires that move, and the shared symbols this
/// save changes for other parts. Shown only when there is something to say; Cancel stops the save. A wire on a removed
/// pin, or a removed symbol pin another part maps (SD-09), stops it with the reason (nothing is dropped silently).
/// </summary>
public sealed class SavePreviewStep(ISymbolLookup lookup, Func<ProjectDocument?> project, Func<SavePreview, Task<bool>> confirm) : IPartSaveStep
{
    public async Task<PartSaveResult> RunAsync(PartSaveContext context, PartEditSession session)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (lines, stop) = Of(context);
        if (stop is not null)
        {
            return PartSaveResult.Stopped(stop);
        }

        return lines.Count == 0 || await confirm(new SavePreview(lines)).ConfigureAwait(true) ? PartSaveResult.Continue : PartSaveResult.Stopped(string.Empty);
    }

    /// <summary>The lines of the preview, or the reason the save cannot be done.</summary>
    public (IReadOnlyList<string> Lines, string? Stop) Of(PartSaveContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Target is ISymbolSaveTarget symbolTarget)
        {
            // K-07: only the symbol is saved; what it does is what SD-09 does to the target's parts.
            if (context.Symbols.Count == 0)
            {
                return ([], null);
            }

            var plan = symbolTarget.Plan(context.Symbols[0]);
            return plan.Stop is not null ? ([], plan.Stop) : (plan.Lines(), null);
        }

        var lines = new List<string>();
        var part = context.Draft;
        var document = context.Target is ProjectPartTarget ? project() : null;
        var previous = document?.LocalParts.GetValueOrDefault(part.Id) ?? context.Previous;
        if (previous is not null)
        {
            var diff = PartDiff.Compare(previous, part);
            lines.AddRange(diff.Renamed.Select(r => LibraryStrings.Format(LibraryStrings.PreviewPinRenamed, Name(r.From), Name(r.To))));
            lines.AddRange(diff.Removed.Select(p => LibraryStrings.Format(LibraryStrings.PreviewPinRemoved, Name(p))));
            if (document is not null && diff.PinsChanged && Devices(document, part.Id) is { Count: > 0 } devices)
            {
                bool On(PinRef pin, IEnumerable<LocalPinRef> pins) => devices.Contains(pin.Device) && pins.Contains(pin.Local);
                var dropped = document.Wires.Values.Count(w => On(w.A, diff.Removed) || On(w.B, diff.Removed));
                if (dropped > 0)
                {
                    return ([], LibraryStrings.Format(LibraryStrings.PreviewWiresOnRemovedPins, dropped));
                }

                var renamed = diff.Renamed.Select(r => r.From).ToList();
                lines.Add(LibraryStrings.Format(LibraryStrings.PreviewDevices, devices.Count));
                if (document.Wires.Values.Count(w => On(w.A, renamed) || On(w.B, renamed)) is > 0 and var moving)
                {
                    lines.Add(LibraryStrings.Format(LibraryStrings.PreviewWiresMove, moving));
                }
            }
        }

        foreach (var symbol in context.Symbols)
        {
            var others = lookup.PartsMapping(symbol.Id, part.Id);
            if (others.Count == 0)
            {
                continue;
            }

            // SD-09: a symbol pin another part maps may not go (a renamed one counts as gone: its maps would break).
            var gone = (lookup.Find(symbol.Id)?.Pins ?? []).Select(p => p.Id).Where(id => symbol.Pins.All(p => p.Id != id)).ToHashSet(StringComparer.Ordinal);
            foreach (var pin in gone)
            {
                var mapping = others.Where(p => p.SymbolMaps.Any(m => m.Symbol == symbol.Id && m.PinMap.ContainsKey(pin))).Select(p => p.Mpn).ToList();
                if (mapping.Count > 0)
                {
                    return ([], LibraryStrings.Format(LibraryStrings.SymbolPinMapped, pin, string.Join(", ", mapping)));
                }
            }

            lines.Add(LibraryStrings.Format(LibraryStrings.PreviewSharedSymbol, symbol.Id.Value, others.Count, string.Join(", ", others.Select(p => p.Mpn).Take(5))));
        }

        return (lines, null);
    }

    private static HashSet<DeviceId> Devices(ProjectDocument document, PartId part) =>
        [.. document.Devices.Values.Where(d => DeviceParts.Uses(d, part)).Select(d => d.Id)];

    private static string Name(LocalPinRef pin) => pin.Pin;
}
