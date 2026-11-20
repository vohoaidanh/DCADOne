// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// CR-19: how one text of a placed symbol differs from its default (<see cref="SymbolInstance.Texts"/>): shown or hidden,
/// placed by hand, turned to 90°. Only what differs is kept.
/// </summary>
public sealed record SymbolText
{
    /// <summary>Null = as the field's default (<see cref="SymbolTextFields.IsShown"/>).</summary>
    public bool? Shown { get; init; }

    /// <summary>
    /// Where the text's centre sits in the symbol's own drawing (<see cref="SymbolInstance.ToSymbol"/>), once it is moved by
    /// hand; null = where the field puts it. It belongs to the symbol: turned or mirrored, the symbol takes it along - beside
    /// the same pin, on the same side of the body - and the text itself stays upright.
    /// </summary>
    public Point2? At { get; init; }

    /// <summary>Reads bottom to top; texts are otherwise upright.</summary>
    public bool Vertical { get; init; }

    /// <summary>True when nothing differs from the default (the entry is dropped).</summary>
    public bool IsDefault => Shown is null && At is null && !Vertical;
}

/// <summary>
/// CR-19: the names of the texts a placed symbol can show - its device's properties, an attribute of its part, the number
/// or the name of a pin it shows. Open strings: a field this build does not know is kept and not drawn.
/// </summary>
public static class TextField
{
    public const string Tag = "tag";
    public const string Value = "value";
    public const string Description = "description";
    public const string Part = "part";
    public const string Manufacturer = "manufacturer";
    public const string Location = "location";

    private const string AttributePrefix = "attr:";
    private const string PinNumberPrefix = "pin.number:";
    private const string PinNamePrefix = "pin.name:";

    /// <summary>The device's own texts, in the order a symbol lists them.</summary>
    public static IReadOnlyList<string> DeviceFields { get; } = [Tag, Value, Description, Part, Manufacturer, Location];

    public static string Attribute(string key) => AttributePrefix + key;

    public static string PinNumber(LocalPinRef pin) => $"{PinNumberPrefix}{pin.Port}.{pin.Pin}";

    public static string PinName(LocalPinRef pin) => $"{PinNamePrefix}{pin.Port}.{pin.Pin}";

    public static bool TryAttribute(string field, out string key) => TryRest(field, AttributePrefix, out key);

    public static bool TryPinNumber(string field, out LocalPinRef pin) => TryPin(field, PinNumberPrefix, out pin);

    public static bool TryPinName(string field, out LocalPinRef pin) => TryPin(field, PinNamePrefix, out pin);

    /// <summary>
    /// The symbol anchor a field sits at when the drawing has one: <c>label.tag</c>, <c>label.description</c>, <c>label.part</c>,
    /// <c>label.value</c> (as before CR-19), <c>label.attr:&lt;key&gt;</c>…; a pin's text by its field name.
    /// </summary>
    public static string AnchorName(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.StartsWith("pin.", StringComparison.Ordinal) ? field : "label." + field;
    }

    private static bool TryRest(string field, string prefix, out string rest)
    {
        ArgumentNullException.ThrowIfNull(field);
        rest = field.StartsWith(prefix, StringComparison.Ordinal) ? field[prefix.Length..] : string.Empty;
        return rest.Length > 0;
    }

    /// <summary><c>port.pin</c>: the port is everything before the first dot (a port id has none), the pin the rest.</summary>
    private static bool TryPin(string field, string prefix, out LocalPinRef pin)
    {
        pin = default;
        if (!TryRest(field, prefix, out var rest))
        {
            return false;
        }

        var dot = rest.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot == rest.Length - 1)
        {
            return false;
        }

        pin = new LocalPinRef(rest[..dot], rest[(dot + 1)..]);
        return true;
    }
}
