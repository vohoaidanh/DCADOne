// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>
/// Kind of library part (CORE-B5): an open value, written in files as its text. The constants are dcad's own
/// categories; a plugin adds a namespaced one (<c>dcad.panel/din-rail</c>).
/// </summary>
public readonly record struct PartCategory : IComparable<PartCategory>
{
    private readonly string? _value;

    private PartCategory(string value) => _value = value;

    public static PartCategory Ecu { get; } = new("ecu");

    public static PartCategory Controller { get; } = new("controller");

    public static PartCategory Relay { get; } = new("relay");

    public static PartCategory Fuse { get; } = new("fuse");

    public static PartCategory Switch { get; } = new("switch");

    public static PartCategory Lamp { get; } = new("lamp");

    public static PartCategory Motor { get; } = new("motor");

    public static PartCategory Sensor { get; } = new("sensor");

    public static PartCategory Battery { get; } = new("battery");

    public static PartCategory Actuator { get; } = new("actuator");

    public static PartCategory ConnectorHousing { get; } = new("connectorHousing");

    public static PartCategory Terminal { get; } = new("terminal");

    public static PartCategory Seal { get; } = new("seal");

    public static PartCategory WireType { get; } = new("wireType");

    public static PartCategory Cable { get; } = new("cable");

    public static PartCategory Splice { get; } = new("splice");

    public static PartCategory GroundPoint { get; } = new("groundPoint");

    public static PartCategory InlineConnector { get; } = new("inlineConnector");

    public static PartCategory FuseRelayBox { get; } = new("fuseRelayBox");

    public static PartCategory Generic { get; } = new("generic");

    /// <summary>dcad's own categories.</summary>
    public static IReadOnlyList<PartCategory> BuiltIn { get; } =
    [
        Ecu, Controller, Relay, Fuse, Switch, Lamp, Motor, Sensor, Battery, Actuator, ConnectorHousing, Terminal, Seal,
        WireType, Cable, Splice, GroundPoint, InlineConnector, FuseRelayBox, Generic,
    ];

    public string Value => _value ?? string.Empty;

    /// <summary>False for what is never a device on its own: housings, terminals, seals, wire types, cables.</summary>
    public bool IsDevice => this != ConnectorHousing && this != Terminal && this != Seal && this != WireType && this != Cable;

    public static PartCategory Parse(string text) =>
        TryParse(text, out var category)
            ? category
            : throw new FormatException($"'{text}' is not a valid part category.");

    /// <summary>Accepts one of dcad's own names (<c>wireType</c>) or a lower-case <c>namespace/name</c>; a bare name dcad does not define is a typo.</summary>
    public static bool TryParse(string? text, out PartCategory category)
    {
        category = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var slash = text.IndexOf('/', StringComparison.Ordinal);
        var valid = slash < 0
            ? BuiltIn.Any(c => c.Value == text)
            : IsNamespaced(text[..slash]) && IsNamespaced(text[(slash + 1)..]);
        if (valid)
        {
            category = new PartCategory(text);
        }

        return valid;
    }

    public static bool operator <(PartCategory left, PartCategory right) => left.CompareTo(right) < 0;

    public static bool operator <=(PartCategory left, PartCategory right) => left.CompareTo(right) <= 0;

    public static bool operator >(PartCategory left, PartCategory right) => left.CompareTo(right) > 0;

    public static bool operator >=(PartCategory left, PartCategory right) => left.CompareTo(right) >= 0;

    /// <summary>Ordered by value, so a category can key the document's sorted dictionaries.</summary>
    public int CompareTo(PartCategory other) => string.CompareOrdinal(Value, other.Value);

    public override string ToString() => Value;

    private static bool IsNamespaced(string segment) =>
        segment.Length > 0 && char.IsAsciiLetterLower(segment[0])
        && segment.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-');
}
