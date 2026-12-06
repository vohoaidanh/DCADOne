// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>
/// ADR 0023 §2: the id of a product group - a lower-case path of any depth, domain first (<c>electrical/relays/mini</c>).
/// The groups themselves are library data (<see cref="ProductGroup"/>); the constants here are the few groups dcad's own
/// code names, written once.
/// </summary>
public readonly record struct ProductGroupId : IComparable<ProductGroupId>
{
    private readonly string? _value;

    private ProductGroupId(string value) => _value = value;

    public static ProductGroupId Ecu { get; } = new("electrical/control/ecu");

    public static ProductGroupId Controller { get; } = new("electrical/control/controller");

    public static ProductGroupId Relay { get; } = new("electrical/relays");

    public static ProductGroupId Fuse { get; } = new("electrical/protection");

    public static ProductGroupId Switch { get; } = new("electrical/switches");

    public static ProductGroupId Lamp { get; } = new("electrical/loads/lamp");

    public static ProductGroupId Motor { get; } = new("electrical/loads/motor");

    public static ProductGroupId Sensor { get; } = new("electrical/sensing");

    public static ProductGroupId Battery { get; } = new("electrical/supply/battery");

    public static ProductGroupId Actuator { get; } = new("electrical/loads/solenoid");

    public static ProductGroupId ConnectorHousing { get; } = new("electrical/harness/housing");

    public static ProductGroupId Terminal { get; } = new("electrical/harness/terminal");

    public static ProductGroupId Seal { get; } = new("electrical/harness/seal");

    public static ProductGroupId WireType { get; } = new("electrical/conductors/wire");

    public static ProductGroupId Cable { get; } = new("electrical/conductors/cable");

    public static ProductGroupId Splice { get; } = new("electrical/connection/splice");

    public static ProductGroupId GroundPoint { get; } = new("electrical/connection/ground-point");

    public static ProductGroupId InlineConnector { get; } = new("electrical/connection/inline-connector");

    public static ProductGroupId FuseRelayBox { get; } = new("electrical/distribution/fuse-relay-box");

    public static ProductGroupId Generic { get; } = new("electrical/other");

    /// <summary>The groups dcad's own code names.</summary>
    public static IReadOnlyList<ProductGroupId> BuiltIn { get; } =
    [
        Ecu, Controller, Relay, Fuse, Switch, Lamp, Motor, Sensor, Battery, Actuator, ConnectorHousing, Terminal, Seal,
        WireType, Cable, Splice, GroundPoint, InlineConnector, FuseRelayBox, Generic,
    ];

    public string Value => _value ?? string.Empty;

    /// <summary>The group above this one; null for a domain (<c>electrical</c>).</summary>
    public ProductGroupId? Parent => Value.LastIndexOf('/') is var slash and > 0 ? new ProductGroupId(Value[..slash]) : null;

    /// <summary>The last segment (<c>mini</c> of <c>electrical/relays/mini</c>).</summary>
    public string Name => Value[(Value.LastIndexOf('/') + 1)..];

    /// <summary>True for this group and every group under it (<c>electrical/relays/mini</c> is within <c>electrical/relays</c>).</summary>
    public bool IsWithin(ProductGroupId group) =>
        Value == group.Value || (Value.StartsWith(group.Value, StringComparison.Ordinal) && Value.Length > group.Value.Length && Value[group.Value.Length] == '/');

    public static ProductGroupId Parse(string text) =>
        TryParse(text, out var group)
            ? group
            : throw new FormatException($"'{text}' is not a valid product group id.");

    /// <summary>Accepts a path of lower-case segments (letters, digits, <c>.</c>, <c>_</c>, <c>-</c>) joined by <c>/</c>.</summary>
    public static bool TryParse(string? text, out ProductGroupId group)
    {
        group = default;
        if (string.IsNullOrEmpty(text) || !text.Split('/').All(IsSegment))
        {
            return false;
        }

        group = new ProductGroupId(text);
        return true;
    }

    public static bool operator <(ProductGroupId left, ProductGroupId right) => left.CompareTo(right) < 0;

    public static bool operator <=(ProductGroupId left, ProductGroupId right) => left.CompareTo(right) <= 0;

    public static bool operator >(ProductGroupId left, ProductGroupId right) => left.CompareTo(right) > 0;

    public static bool operator >=(ProductGroupId left, ProductGroupId right) => left.CompareTo(right) >= 0;

    /// <summary>Ordered by value, so a category can key the document's sorted dictionaries.</summary>
    public int CompareTo(ProductGroupId other) => string.CompareOrdinal(Value, other.Value);

    public override string ToString() => Value;

    private static bool IsSegment(string segment) =>
        segment.Length > 0 && char.IsAsciiLetterLower(segment[0])
        && segment.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-');
}
