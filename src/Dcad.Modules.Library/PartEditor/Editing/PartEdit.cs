// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// One named change of a part draft (D-76): what Undo says ("Add 12 pins to X1") and how it turns the draft into the
/// next one. Every screen - a tab, the pin grid, a wizard, the Library Manager's in-place edit - only makes edits; a
/// paste or a pattern of pins is ONE edit, so it is one undo step.
/// </summary>
public interface IPartEdit
{
    string Description { get; }

    /// <summary>The draft after the change; the same instance when there is nothing to change.</summary>
    Part Apply(Part part);
}

/// <summary>An edit from a description and a function (the named edits of <see cref="PartEdits"/> are made this way).</summary>
public sealed class PartEdit(string description, Func<Part, Part> apply) : IPartEdit
{
    public string Description { get; } = description;

    public Part Apply(Part part) => apply(part);
}

/// <summary>The named edits of the General fields (PE-04); the pin, link and symbol edits join them in S4 c / d.</summary>
public static class PartEdits
{
    /// <param name="idFollows">A new part (PE-04): the id follows the maker and the part number until it is saved.</param>
    public static IPartEdit Maker(string value, bool idFollows = false) =>
        new PartEdit(Describe(LibraryStrings.FieldMaker, value), p => FollowId(p with { Manufacturer = value.Trim() }, idFollows));

    /// <param name="idFollows">A new part (PE-04): the id follows the maker and the part number until it is saved.</param>
    public static IPartEdit PartNumber(string value, bool idFollows = false) =>
        new PartEdit(Describe(LibraryStrings.FieldPartNumber, value), p => FollowId(p with { Mpn = value.Trim() }, idFollows));

    private static Part FollowId(Part part, bool follows) =>
        follows && PartStarts.IdFor(part.Manufacturer, part.Mpn) is { } id ? part with { Id = id } : part;

    public static IPartEdit Description(string value) =>
        new PartEdit(Describe(LibraryStrings.FieldDescription, value), p => p with { Description = value.Trim() });

    public static IPartEdit Category(PartCategory category) =>
        new PartEdit(Describe(LibraryStrings.FieldCategory, category.Value), p => p with { Category = category });

    /// <summary>Empty = the category's prefix.</summary>
    public static IPartEdit TagPrefix(string value) =>
        new PartEdit(Describe(LibraryStrings.FieldTagPrefix, value), p => p with { TagPrefix = value.Trim().Length == 0 ? null : value.Trim().ToUpperInvariant() });

    /// <summary>A new part's id follows its maker and part number until it is saved (PE-04); a saved one never changes id
    /// in place (that is Save as).</summary>
    public static IPartEdit Id(PartId id) =>
        new PartEdit(Describe(LibraryStrings.FieldId, id.Value), p => p with { Id = id });

    public static IPartEdit License(string value) =>
        new PartEdit(Describe(LibraryStrings.FieldLicense, value), p => p with
        {
            Provenance = (p.Provenance ?? new Provenance("manual")) with { License = value.Trim().Length == 0 ? null : value.Trim() },
        });

    public static IPartEdit Verified(bool on) =>
        new PartEdit(Describe(LibraryStrings.FieldVerified, on ? "✓" : "–"), p => p with { Completeness = on ? Completeness.Verified : PartValidator.Validate(p with { Completeness = Completeness.Stub }).Completeness });

    private static string Describe(string field, string value) => LibraryStrings.Format(LibraryStrings.SetField, field, value);
}
