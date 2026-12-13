// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Sdk.Library;

/// <summary>What writing a part field gives: the changed part, or why the text is not a value of the field.</summary>
public sealed record PartFieldWrite(Part? Part, string? Error)
{
    public static PartFieldWrite Ok(Part part) => new(part, null);

    public static PartFieldWrite Fail(string error) => new(null, error);
}

/// <summary>
/// One row of a part section: a label, the value as shown, and how typed text changes the part (no writer = read only). A
/// field never saves anything itself; the page saves the part it gives.
/// </summary>
public sealed class PartSectionField(string label, Func<Part, string> read, Func<Part, string, PartFieldWrite>? write = null)
{
    public string Label { get; } = label;

    public bool IsReadOnly => write is null;

    /// <summary>The values a choice field takes; null = free text.</summary>
    public IReadOnlyList<string>? Choices { get; init; }

    /// <summary>What the field is for and how to type it (CR-28).</summary>
    public string? Hint { get; init; }

    /// <summary>The text spans lines (a list of functions or pins).</summary>
    public bool IsMultiline { get; init; }

    public string Read(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return read(part);
    }

    public PartFieldWrite Write(Part part, string text)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(text);
        return write is null ? PartFieldWrite.Fail(Label) : write(part, text);
    }
}

/// <summary>What a part section is shown with: the catalog (groups, blocks, symbols) and the field definitions.</summary>
public sealed record PartSectionContext(IPartCatalog Catalog, IReadOnlyList<AttributeDef> Definitions, string Language);

/// <summary>
/// P9 (ADR 0023, EPLAN's part tabs): one tab of the part detail on the Parts page - General, Technical data, Functions and
/// connection points, Harness, Mechanical, Free properties are dcad's; a plugin adds a tab for a kind of part of its own.
/// Tabs are listed by <see cref="Order"/>; a tab shows only for the parts it <see cref="AppliesTo"/>.
/// </summary>
public interface IPartSectionContribution
{
    /// <summary>Unique among part sections, e.g. <c>general</c>.</summary>
    string Id { get; }

    string Title { get; }

    int Order { get; }

    bool AppliesTo(Part part, PartSectionContext context);

    IReadOnlyList<PartSectionField> Fields(Part part, PartSectionContext context);
}
