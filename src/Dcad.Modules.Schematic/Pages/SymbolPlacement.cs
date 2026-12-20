// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// What taking a library symbol in hand creates (SF-03, SF-04, ADR 0023 §3): a device with no part and one function of the
/// symbol's block, with the value typed for the block's value field ("20 A"), or - a real part chosen in the Tool tab's
/// Part combo (SF-07) - a device of that part. Nothing here writes to the document.
/// </summary>
public sealed class SymbolPlacement
{
    private SymbolPlacement(SymbolRef symbol, LibrarySymbol librarySymbol, Part? part, AttributeDef? field, string value, IReadOnlyList<string> roles)
    {
        Symbol = symbol;
        LibrarySymbol = librarySymbol;
        Part = part;
        Field = field;
        Value = value;
        Roles = roles;
    }

    public SymbolRef Symbol { get; }

    public LibrarySymbol LibrarySymbol { get; }

    /// <summary>The block the symbol draws.</summary>
    public FunctionTypeId Block => FunctionTypes.ForSymbol(LibrarySymbol);

    /// <summary>The real part a new device gets; null = a device with no part (ADR 0023 §3).</summary>
    public Part? Part { get; }

    /// <summary>The block's value field (a fuse's rating); null when the block has none.</summary>
    public AttributeDef? Field { get; }

    /// <summary>The value as kept ("20", "4700"); empty = none.</summary>
    public string Value { get; }

    /// <summary>The functions a new device's symbols draw, the one this symbol draws first.</summary>
    public IReadOnlyList<string> Roles { get; }

    /// <summary>The function <see cref="Symbol"/> draws.</summary>
    public string Role => Roles[0];

    /// <summary>True when a value is asked for (SF-04): a device with no part whose block has a value field.</summary>
    public bool TakesValue => Part is null && Field is not null;

    /// <summary>The unit shown beside the value box (CR-19); null for a plain number or no value.</summary>
    public string? Unit => TakesValue ? Field!.UnitLabel() : null;

    /// <summary>The value in its display form ("20 A"); empty without one.</summary>
    public string DisplayValue => Value.Length == 0 || Field is null ? string.Empty : Field.FormatValue(Value);

    /// <summary>
    /// Resolves <paramref name="symbol"/> for a device with no part, with the value the user typed (empty or null = none).
    /// False with a message when the symbol is unknown (empty message) or the value is not one.
    /// </summary>
    public static bool TryCreate(ProjectDocument document, IPartCatalog catalog, SymbolRef symbol, string? valueText, [NotNullWhen(true)] out SymbolPlacement? placement, out string error)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        placement = null;
        error = string.Empty;
        if (!SymbolResolver.TryResolveLibrary(document, catalog, symbol, out var librarySymbol))
        {
            return false;
        }

        var block = FunctionTypes.ForSymbol(librarySymbol);
        var field = DeviceProperties.ValueField(document, catalog, block);
        var value = string.Empty;
        var typed = valueText?.Trim() ?? string.Empty;
        if (typed.Length > 0 && (field is null || !DeviceProperties.TryRead(field, typed, out value, out _)))
        {
            error = SchematicStrings.Format(SchematicStrings.ValueInvalid, typed);
            return false;
        }

        placement = new SymbolPlacement(symbol, librarySymbol, null, field, value, [SymbolFirst.NextId(new Device { Id = default, Tag = string.Empty }, block)]);
        return true;
    }

    /// <summary>A real part in place of a device with no part (SF-07): what the Part combo chooses. Null when the symbol is unknown.</summary>
    public static SymbolPlacement? ForPart(ProjectDocument document, IPartCatalog catalog, SymbolRef symbol, Part part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        return SymbolResolver.TryResolveLibrary(document, catalog, symbol, out var librarySymbol)
            ? new SymbolPlacement(symbol, librarySymbol, part, null, string.Empty, RolesOf(document, catalog, part, symbol))
            : null;
    }

    private static List<string> RolesOf(ProjectDocument document, IPartCatalog catalog, Part part, SymbolRef symbol)
    {
        var maps = PartFunctions.Of(document, catalog, part);
        var own = maps.FirstOrDefault(m => SymbolResolver.SymbolOf(document, catalog, m) == symbol)?.Id ?? (maps.Count > 0 ? maps[0].Id : "symbol");
        var roles = new List<string> { own };
        roles.AddRange(maps.Select(m => m.Id).Where(r => r != own));
        return roles;
    }

    /// <summary>The tag a new device of this placement is suggested (SF-09): the part's prefix, else the block's group's.</summary>
    public string SuggestTag(IPartCatalog catalog, IEnumerable<string> existingTags) =>
        Part is { } part
            ? DeviceTagSuggester.Suggest(catalog, part, existingTags)
            : DeviceTagSuggester.Suggest(catalog, ProductGroups.StartingWith(catalog, Block) ?? ProductGroupId.Generic, existingTags);

    /// <summary>
    /// The device a click makes, the function its symbol draws and, for a device with no part, that function (to add with
    /// the symbol, <see cref="Dcad.Core.Commands.Sheets.PlaceFunction"/>).
    /// </summary>
    public (Device Device, string Function, DeviceFunction? NewFunction) NewDevice(ProjectDocument document, IPartCatalog catalog, DeviceId id, string tag)
    {
        if (Part is { } part)
        {
            return (new Device { Id = id, Tag = tag, Parts = DeviceParts.Only(part.Id), Description = part.Description }, Role, null);
        }

        var device = new Device { Id = id, Tag = tag };
        var (function, made) = FunctionFor(document, catalog, device);
        return (device, function, made);
    }

    /// <summary>
    /// ADR 0023 §3: the function the symbol gives <paramref name="device"/> (a new one, or one with no part - same tag, same
    /// device), with the value in hand.
    /// </summary>
    public (string Function, DeviceFunction Made) FunctionFor(ProjectDocument document, IPartCatalog catalog, Device device)
    {
        var (function, made) = SymbolFirst.Function(document, catalog, device, LibrarySymbol);
        return (function, Value.Length > 0 && Field is { } field ? made with { Values = made.Values.SetItem(field.Key, Value) } : made);
    }

    /// <summary>What a role draws: the part's function, or for a device with no part the symbol over its own pins.</summary>
    public SymbolDef? Drawing(ProjectDocument document, IPartCatalog catalog, string? role)
    {
        if (Part is { } part)
        {
            return SymbolResolver.Find(document, catalog, part, role ?? Role);
        }

        var (device, function, made) = NewDevice(document, catalog, default, string.Empty);
        var preview = device with { Functions = device.Functions.SetItem(function, made!) };
        return DeviceParts.TryBody(document, catalog, preview, out var body)
            ? SymbolResolver.ForInstance(document, catalog, body, new SymbolInstance { Id = default, DeviceId = default, Function = function, Symbol = Symbol })
            : null;
    }

    /// <summary>CR-51: the card of the I/O channel the symbol draws, its pin turned <paramref name="by"/>; null for any other symbol, and for
    /// one of a company's library.</summary>
    public SymbolDef? Card(ProjectDocument document, IPartCatalog catalog, string? role, Rotation by, bool mirror)
    {
        var (device, function, made) = NewDevice(document, catalog, default, string.Empty);
        var name = made is null ? role ?? Role : function;
        var preview = made is null ? device : device with { Functions = device.Functions.SetItem(function, made) };
        return DeviceParts.TryBody(document, catalog, preview, out var body) && ChannelBox.IsCardOf(document, catalog, body, name, made is null ? null : Symbol)
            ? SymbolResolver.ForInstance(document, catalog, body, ChannelBox.Card(new SymbolInstance { Id = default, DeviceId = default, Function = name, Rotation = by, Mirrored = mirror }))
            : null;
    }
}
