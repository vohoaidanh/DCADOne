// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// One project item older than its library (LB-30): a part (<see cref="Old"/> / <see cref="New"/>, with the
/// <see cref="Diff"/>) or a symbol (<see cref="OldSymbol"/> / <see cref="NewSymbol"/>). A part derived from an outdated
/// template is listed with the part re-derived from the new one.
/// </summary>
public sealed record LibraryUpdate(Part? Old, Part? New, LibrarySymbol? OldSymbol = null, LibrarySymbol? NewSymbol = null)
{
    public PartDiff? Diff => Old is not null && New is not null ? PartDiff.Compare(Old, New) : null;

    /// <summary>The part or symbol id, as text.</summary>
    public string Id => Old?.Id.Value ?? OldSymbol?.Id.Value ?? string.Empty;

    /// <summary>The source it comes from (a derived part: its template's).</summary>
    public string? Source => Old?.SourceLibrary ?? New?.SourceLibrary ?? OldSymbol?.SourceLibrary;

    public int OldRevision => Old?.Revision ?? OldSymbol?.Revision ?? 0;

    public int NewRevision => New?.Revision ?? NewSymbol?.Revision ?? 0;
}

/// <summary>What the project holds older than the catalog (LB-30, DATA005) and how a part pin is used (derived, never stored).</summary>
public static class LibraryUpdates
{
    /// <summary>
    /// The project's parts and symbols whose library - the source named by their <c>SourceLibrary</c> - has a higher
    /// revision, then the parts derived (SF-05) from an outdated template, re-derived from the new one with their value.
    /// </summary>
    public static IReadOnlyList<LibraryUpdate> Find(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var updates = new List<LibraryUpdate>();
        foreach (var part in document.LocalParts.Values.Where(p => p.SourceLibrary is not null).OrderBy(p => p.Id))
        {
            if (catalog.TryGetPart(part.Id, out var latest) && latest.SourceLibrary == part.SourceLibrary && latest.Revision > part.Revision)
            {
                updates.Add(new LibraryUpdate(part, latest));
            }
        }

        var templates = updates.Where(u => u.New?.Template is not null).ToDictionary(u => u.Old!.Id, u => u.New!);
        foreach (var derived in document.LocalParts.Values.Where(p => p.DerivedFrom is { } t && templates.ContainsKey(t)).OrderBy(p => p.Id))
        {
            var template = templates[derived.DerivedFrom!.Value];
            if (template.Template?.ValueAttribute is { } attribute && derived.Properties.TryGetValue(attribute, out var value) && PartTemplates.IsValue(value))
            {
                var next = PartTemplates.Derive(template, value) with { Revision = derived.Revision + 1 };
                updates.Add(new LibraryUpdate(derived, next));
            }
        }

        foreach (var symbol in document.LocalSymbols.Values.Where(s => s.SourceLibrary is not null).OrderBy(s => s.Id))
        {
            if (catalog.TryGetSymbol(symbol.Id, out var latest) && latest.SourceLibrary == symbol.SourceLibrary && latest.Revision > symbol.Revision)
            {
                updates.Add(new LibraryUpdate(null, null, symbol, latest));
            }
        }

        return updates;
    }

    /// <summary>How many wires, harness cavities and functions with own data of the devices of <paramref name="part"/> use
    /// <paramref name="pin"/> (a removed pin with uses needs a choice before an update).</summary>
    public static int PinUses(ProjectDocument document, PartId part, LocalPinRef pin)
    {
        ArgumentNullException.ThrowIfNull(document);
        var devices = document.Devices.Values.Where(d => DeviceParts.Uses(d, part)).ToList();
        var ids = devices.Select(d => d.Id).ToHashSet();
        var wires = document.Wires.Values.Count(w => (ids.Contains(w.A.Device) && w.A.Local == pin) || (ids.Contains(w.B.Device) && w.B.Local == pin));
        var cavities = devices.Sum(d => d.HarnessConnectors.Values.Count(c => c.PortId == pin.Port && c.Cavities.ContainsKey(pin.Pin)));
        var io = devices.Count(d => d.Functions.Values.Any(f => f.HasOwnData && f.Points.Values.Contains(pin)));
        return wires + cavities + io;
    }
}
