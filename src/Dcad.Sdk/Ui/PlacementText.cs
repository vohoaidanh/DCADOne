// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Sdk.Ui;

/// <summary>What a drag carries onto a page: a device (or one role piece of it), a part, or a library symbol.</summary>
public sealed record PlacementRef(DeviceId? Device = null, string? Role = null, PartId? Part = null, SymbolRef? Symbol = null)
{
    public static PlacementRef None { get; } = new();

    public bool IsNone => Device is null && Part is null && Symbol is null;
}

/// <summary>
/// SY-18, SY-19, D-100: the text of a drag onto a page - the one contract between whatever starts the drag (the Devices
/// tree, the Library page, a plugin's panel) and the page that takes it. Text with a prefix, so it also survives a drag
/// between windows: <c>dcad-device:&lt;guid&gt;[|role]</c>, <c>dcad-part:&lt;id&gt;</c>, <c>dcad-symbol:&lt;id&gt;</c>.
/// </summary>
public static class PlacementText
{
    private const string DevicePrefix = "dcad-device:";
    private const string PartPrefix = "dcad-part:";
    private const string SymbolPrefix = "dcad-symbol:";
    private const char RoleSeparator = '|';

    /// <summary>A device, or one role piece of it (MD-02: a free contact dragged from the Devices tree).</summary>
    public static string Of(DeviceId device, string? role = null) =>
        DevicePrefix + device.Value + (role is null ? string.Empty : RoleSeparator + role);

    public static string Of(PartId part) => PartPrefix + part.Value;

    public static string Of(SymbolRef symbol) => SymbolPrefix + symbol.Value;

    /// <summary>Reads a drag's text; <see cref="PlacementRef.None"/> when it is not one of these.</summary>
    public static PlacementRef Read(string? text)
    {
        if (text is null)
        {
            return PlacementRef.None;
        }

        if (text.StartsWith(DevicePrefix, StringComparison.Ordinal))
        {
            var rest = text[DevicePrefix.Length..];
            var cut = rest.IndexOf(RoleSeparator, StringComparison.Ordinal);
            var role = cut < 0 ? null : rest[(cut + 1)..];
            return Guid.TryParse(cut < 0 ? rest : rest[..cut], out var id) && role is not { Length: 0 }
                ? new PlacementRef(Device: new DeviceId(id), Role: role)
                : PlacementRef.None;
        }

        if (text.StartsWith(PartPrefix, StringComparison.Ordinal) && PartId.TryParse(text[PartPrefix.Length..], out var part))
        {
            return new PlacementRef(Part: part);
        }

        return text.StartsWith(SymbolPrefix, StringComparison.Ordinal) && SymbolRef.TryParse(text[SymbolPrefix.Length..], out var symbol)
            ? new PlacementRef(Symbol: symbol)
            : PlacementRef.None;
    }
}
