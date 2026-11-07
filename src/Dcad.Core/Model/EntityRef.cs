// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// One identity for everything selectable (CORE-E1, D-31): the kind, the id, and a part of the entity where it has no id
/// of its own (a pin, a port). Runtime only, never stored. Its text form <c>kind:id[:sub]</c> is the DRC subject format.
/// </summary>
public readonly record struct EntityRef(string Kind, Guid Id, string? Sub = null)
{
    private const int GuidLength = 36;

    public static EntityRef Of(DeviceId id) => new(EntityKind.Device, id.Value);

    public static EntityRef Of(WireId id) => new(EntityKind.Wire, id.Value);

    public static EntityRef Of(CableId id) => new(EntityKind.Cable, id.Value);

    public static EntityRef Of(HarnessId id) => new(EntityKind.Harness, id.Value);

    public static EntityRef Of(SheetId id) => new(EntityKind.Sheet, id.Value);

    public static EntityRef Of(NetworkId id) => new(EntityKind.Network, id.Value);

    public static EntityRef Of(SymbolInstanceId id) => new(EntityKind.Symbol, id.Value);

    public static EntityRef Of(WireGraphicId id) => new(EntityKind.WireGraphic, id.Value);

    public static EntityRef Of(SignalLabelId id) => new(EntityKind.Label, id.Value);

    public static EntityRef Of(TextNoteId id) => new(EntityKind.Text, id.Value);

    public static EntityRef Of(SheetGraphicId id) => new(EntityKind.SheetGraphic, id.Value);

    /// <exception cref="FormatException"><paramref name="text"/> is not <c>kind:id[:sub]</c>.</exception>
    public static EntityRef Parse(string text) =>
        TryParse(text, out var reference) ? reference : throw new FormatException($"'{text}' is not an entity reference.");

    /// <summary>Reads the text form; a subject that names something else, such as <c>part:acme/relay</c>, is false.</summary>
    public static bool TryParse(string? text, out EntityRef reference)
    {
        reference = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        // A plugin's kind has a colon of its own.
        var start = text.StartsWith(EntityKind.ExtensionPrefix, StringComparison.Ordinal) ? EntityKind.ExtensionPrefix.Length : 0;
        var colon = text.IndexOf(':', start);
        if (colon <= start || text.Length < colon + 1 + GuidLength
            || !Guid.TryParseExact(text.AsSpan(colon + 1, GuidLength), "D", out var id))
        {
            return false;
        }

        var end = colon + 1 + GuidLength;
        if (end == text.Length)
        {
            reference = new EntityRef(text[..colon], id);
            return true;
        }

        if (text[end] != ':' || end + 1 == text.Length)
        {
            return false;
        }

        reference = new EntityRef(text[..colon], id, text[(end + 1)..]);
        return true;
    }

    /// <summary>Ordinal on the kind and the part. A selection compares these while it is drawn, and the id alone is a good hash.</summary>
    public bool Equals(EntityRef other) =>
        Id == other.Id && string.Equals(Kind, other.Kind, StringComparison.Ordinal) && string.Equals(Sub, other.Sub, StringComparison.Ordinal);

    public override int GetHashCode() => Id.GetHashCode();

    public override string ToString() => Sub is null ? $"{Kind}:{Id:D}" : $"{Kind}:{Id:D}:{Sub}";
}
