// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.Parts.Table;

/// <summary>What writing a cell gives: the changed part, or why the text is not a value of the column.</summary>
public sealed record PartWrite(Part? Part, string? Error)
{
    public static PartWrite Ok(Part part) => new(part, null);

    public static PartWrite Fail(string error) => new(null, error);
}

/// <summary>
/// P9: one column of the Parts table - a stable key (the CSV header), the header in the UI language, how a part shows in it
/// and how typed text changes a part. No writer = read only (the id: a saved part never changes id in place).
/// </summary>
public sealed class PartColumn(string key, string header, Func<Part, string> read, Func<Part, string, PartWrite>? write = null)
{
    public string Key { get; } = key;

    public string Header { get; } = header;

    public bool IsReadOnly => write is null;

    /// <summary>The values a choice column takes (a field's choices); null = free text.</summary>
    public IReadOnlyList<string>? Choices { get; init; }

    /// <summary>A technical-data field (a group's or a block's), not one of the part's own columns.</summary>
    public bool IsField { get; init; }

    public string Read(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return read(part);
    }

    public PartWrite Write(Part part, string text)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(text);
        return write is null ? PartWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsColumnReadOnly, Header)) : write(part, text);
    }
}

/// <summary>
/// P9 (EPLAN parts management): the columns of the Parts table - the part's own (id, product group, maker, part number,
/// description, tag prefix), then the technical-data fields of the group (its own, its parents', its starting blocks').
/// </summary>
public static class PartColumns
{
    public const string Id = "id";
    public const string Group = "group";
    public const string Maker = "maker";
    public const string PartNumber = "partNumber";
    public const string Description = "description";
    public const string TagPrefix = "tagPrefix";

    /// <summary>The part's own columns, every group the same.</summary>
    public static IReadOnlyList<PartColumn> Own(IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return
        [
            new(Id, LibraryStrings.FieldId, p => p.Id.Value),
            new(Group, LibraryStrings.PartsColumnGroup, p => p.Group.Value, (p, text) => WriteGroup(catalog, p, text)),
            new(Maker, LibraryStrings.FieldMaker, p => p.Manufacturer, (p, text) => Required(text, LibraryStrings.FieldMaker, v => p with { Manufacturer = v })),
            new(PartNumber, LibraryStrings.FieldPartNumber, p => p.Mpn, (p, text) => Required(text, LibraryStrings.FieldPartNumber, v => p with { Mpn = v })),
            new(Description, LibraryStrings.FieldDescription, p => p.Description, (p, text) => PartWrite.Ok(p with { Description = text.Trim() })),
            new(TagPrefix, LibraryStrings.FieldTagPrefix, p => p.TagPrefix ?? string.Empty,
                (p, text) => PartWrite.Ok(p with { TagPrefix = text.Trim().Length == 0 ? null : text.Trim().ToUpperInvariant() })),
        ];
    }

    /// <summary>The columns of a group's table: the own ones, then the fields a new part of the group has.</summary>
    public static IReadOnlyList<PartColumn> For(IPartCatalog catalog, IReadOnlyList<AttributeDef> definitions, ProductGroupId group)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(definitions);
        var probe = ProductGroups.NewPart(catalog, group, PartId.Parse("x/x"), string.Empty, string.Empty);
        return [.. Own(catalog), .. PartAttributes.FieldsOf(probe, catalog).Select(key => Field(catalog, definitions, key))];
    }

    /// <summary>The columns of several parts (every group under a tree node, an export): the own ones, then each part's
    /// fields once, in the order the parts bring them.</summary>
    public static IReadOnlyList<PartColumn> ForParts(IPartCatalog catalog, IReadOnlyList<AttributeDef> definitions, IEnumerable<Part> parts)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(parts);
        var keys = parts.SelectMany(p => PartAttributes.FieldsOf(p, catalog)).Distinct(StringComparer.Ordinal);
        return [.. Own(catalog), .. keys.Select(key => Field(catalog, definitions, key))];
    }

    /// <summary>The column of the field <paramref name="key"/>: its definition's name, unit and choices; a number is typed in
    /// any unit of its quantity and kept in the base unit (CR-19); an empty cell takes the value away.</summary>
    public static PartColumn Field(IPartCatalog catalog, IReadOnlyList<AttributeDef> definitions, string key)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(definitions);
        var definition = definitions.FirstOrDefault(d => d.Key == key) ?? StandardAttributes.Find(key);
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var header = definition is null ? key : definition.NameIn(language) + (definition.UnitLabel() is { } unit ? $" ({unit})" : string.Empty);
        return new PartColumn(
            key,
            header,
            p => PartAttributes.ValueOf(p, definitions, key),
            (p, text) =>
            {
                var typed = text.Trim();
                if (typed.Length == 0)
                {
                    return PartWrite.Ok(PartAttributes.WithValue(p, catalog, key, string.Empty));
                }

                var kept = definition is null ? typed : definition.ParseValue(typed);
                return kept is null
                    ? PartWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsValueInvalid, typed, header))
                    : PartWrite.Ok(PartAttributes.WithValue(p, catalog, key, kept));
            })
        {
            IsField = true,
            Choices = definition is { Kind: AttributeKind.Choice } ? [.. definition.Choices] : null,
        };
    }

    private static PartWrite Required(string text, string name, Func<string, Part> apply) =>
        text.Trim() is { Length: > 0 } value ? PartWrite.Ok(apply(value)) : PartWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsValueRequired, name));

    private static PartWrite WriteGroup(IPartCatalog catalog, Part part, string text) =>
        ProductGroupId.TryParse(text.Trim(), out var group) && PartCategories.Of(catalog).Contains(group)
            ? PartWrite.Ok(part with { Group = group })
            : PartWrite.Fail(LibraryStrings.Format(LibraryStrings.PartsGroupUnknown, text.Trim()));
}
