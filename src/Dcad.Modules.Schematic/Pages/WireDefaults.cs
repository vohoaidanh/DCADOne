// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// "New wire defaults" (docs/07-ui-ux.md section 5): CSA from the pins' <see cref="PinDef.RecommendedCsaMm2"/>,
/// else the last used CSA; color the last used one. The number is a provisional next free integer, or the one typed
/// for the next wire (the ribbon's Number, SR-WIRE-06) - RENUMBER assigns the real numbering scheme later. Shared by
/// every sheet editor, so "last used" means last used anywhere in the session. <see cref="Changed"/> keeps the ribbon's
/// wire-default combos (SR-WIRE-04…06) current whoever changes a value (the ribbon, Properties, a command).
/// </summary>
public sealed class WireDefaults
{
    private double _lastCsaMm2 = 0.5;
    private string _lastColor = "BK";
    private string? _nextNumber;

    public event EventHandler? Changed;

    public double LastCsaMm2
    {
        get => _lastCsaMm2;
        set => Set(ref _lastCsaMm2, value);
    }

    public string LastColor
    {
        get => _lastColor;
        set => Set(ref _lastColor, value);
    }

    /// <summary>The number typed for the next new wire; null = the next free number ("auto"). Once a wire has it (the
    /// wire was added - not merely drawn and then refused), numbering is automatic again (<see cref="NumberFor"/>).</summary>
    public string? NextNumber
    {
        get => _nextNumber;
        set => Set(ref _nextNumber, string.IsNullOrWhiteSpace(value) ? null : value.Trim());
    }

    public Wire Create(ProjectDocument document, IPartCatalog catalog, PinRef a, PinRef b)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var recommended = new[] { a, b }
            .Select(pin => RecommendedCsa(document, catalog, pin))
            .OfType<double>()
            .DefaultIfEmpty(LastCsaMm2)
            .Max();

        var number = NumberFor(document);
        return new Wire
        {
            Id = WireId.New(),
            Number = number,
            A = a,
            B = b,
            CsaMm2 = recommended,
            Color = LastColor,
        };
    }

    private static double? RecommendedCsa(ProjectDocument document, IPartCatalog catalog, PinRef pin) =>
        document.Devices.TryGetValue(pin.Device, out var device) && PartResolver.TryResolve(document, catalog, device.PartId, out var part)
            ? PartPins.FindPinDef(part, pin.Local)?.RecommendedCsaMm2
            : null;

    /// <summary>The number the next new wire in <paramref name="document"/> takes: the typed one while no wire has it yet,
    /// else the next free one.</summary>
    public string NumberFor(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return TypedNumberPending(document) ? NextNumber! : NextFreeNumber(document);
    }

    /// <summary>Whether a typed number waits for its wire in <paramref name="document"/>.</summary>
    public bool TypedNumberPending(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return NextNumber is { } typed && !document.Wires.Values.Any(w => string.Equals(w.Number, typed, StringComparison.Ordinal));
    }

    /// <summary>The next free integer wire number (non-numeric numbers are ignored).</summary>
    public static string NextFreeNumber(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var highest = 0;
        foreach (var wire in document.Wires.Values)
        {
            if (int.TryParse(wire.Number, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            {
                highest = Math.Max(highest, n);
            }
        }

        return (highest + 1).ToString(CultureInfo.InvariantCulture);
    }

    private void Set<T>(ref T field, T value)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
