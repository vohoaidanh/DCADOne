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

    /// <summary>The draft after the change; an equal draft when there is nothing to change.</summary>
    ComponentDraft Apply(ComponentDraft draft);
}

/// <summary>An edit of the part alone (the named edits of <see cref="PartEdits"/> are made this way); the draft's
/// symbols stay as they are.</summary>
public sealed class PartEdit(string description, Func<Part, Part> apply) : IPartEdit
{
    public string Description { get; } = description;

    public ComponentDraft Apply(ComponentDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return draft.WithPart(apply(draft.Part));
    }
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

    public static IPartEdit Category(ProductGroupId category) =>
        new PartEdit(Describe(LibraryStrings.FieldCategory, category.Value), p => p with { Group = category });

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

    /// <summary>A field of one pin (name, function, current, CSA): one step "Set Name of pin 30 to COM".</summary>
    /// <summary>PE-04 Template: the part becomes a template (SF-05) with these settings, or stops being one (null).</summary>
    public static IPartEdit Template(PartTemplate? template) =>
        new PartEdit(LibraryStrings.StepTemplate, p => p with { Template = template });

    /// <summary>PE-04 *Default for*: placing <paramref name="symbol"/> alone creates this part (ADR 0020 §3), or no more.</summary>
    public static IPartEdit DefaultFor(SymbolRef symbol, bool on) =>
        new PartEdit(LibraryStrings.Format(LibraryStrings.StepDefaultFor, symbol.Value), p => on
            ? p.DefaultFor.Contains(symbol) ? p : p with { DefaultFor = [.. p.DefaultFor, symbol] }
            : p with { DefaultFor = [.. p.DefaultFor.Where(s => s != symbol)] });

    /// <summary>PE-09: an attribute set to <paramref name="value"/> as kept (empty removes it).</summary>
    public static IPartEdit Attribute(string key, string value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepAttribute, key), p => value.Length == 0
            ? p with { Properties = p.Properties.Remove(key) }
            : p with { Properties = p.Properties.SetItem(key, value) });
    }

    /// <summary>CR-19: an attribute the part defines itself (a name, a kind, a quantity) with its value.</summary>
    public static IPartEdit OwnAttribute(AttributeDef definition, string value)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(value);
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepAttribute, definition.Key), p => p with
        {
            FreeProperties = [.. p.FreeProperties.Where(d => d.Key != definition.Key), definition],
            Properties = p.Properties.SetItem(definition.Key, value),
        });
    }

    /// <summary>CR-19: the attribute goes - its value, the part's own definition of it, and its text on the page.</summary>
    public static IPartEdit RemoveAttribute(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepAttribute, key), p => p with
        {
            Properties = p.Properties.Remove(key),
            FreeProperties = [.. p.FreeProperties.Where(d => d.Key != key)],
            ShownTexts = [.. p.ShownTexts.Where(f => f != Dcad.Core.Model.TextField.Attribute(key))],
        });
    }

    /// <summary>CR-19: whether a placed symbol of the part shows <paramref name="field"/> by default.</summary>
    public static IPartEdit ShownText(string field, bool shown)
    {
        ArgumentNullException.ThrowIfNull(field);
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepShownText, field), p => p with
        {
            ShownTexts = shown
                ? (p.ShownTexts.Contains(field) ? p.ShownTexts : [.. p.ShownTexts, field])
                : [.. p.ShownTexts.Where(f => f != field)],
        });
    }

    /// <summary>CR-21: the look of one kind (or field) of the part's symbol texts changes; an empty style removes the entry.</summary>
    public static IPartEdit TextStyle(string key, Func<Dcad.Core.Model.TextStyle, Dcad.Core.Model.TextStyle> change)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(change);
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepTextStyle, key), p =>
        {
            var style = change(p.TextStyles.GetValueOrDefault(key) ?? Dcad.Core.Model.TextStyle.Empty);
            return p with { TextStyles = style.IsEmpty ? p.TextStyles.Remove(key) : p.TextStyles.SetItem(key, style) };
        });
    }

    public static IPartEdit PinField(LocalPinRef pin, string field, string value, Func<PinDef, PinDef> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new PartEdit(LibraryStrings.Format(LibraryStrings.StepPinField, field, pin.Pin, value), p => p with
        {
            ConnectionPoints = [.. p.ConnectionPoints.Select(port => port.Id != pin.Port ? port : port with { Pins = [.. port.Pins.Select(x => x.Id == pin.Pin ? change(x) : x)] })],
        });
    }

    private static string Describe(string field, string value) => LibraryStrings.Format(LibraryStrings.SetField, field, value);
}
