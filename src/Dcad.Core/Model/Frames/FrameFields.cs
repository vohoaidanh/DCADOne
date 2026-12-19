// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;
using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// CR-46: the fields of plot frames - the standard ones, which of them a frame prints, and their values. The one place that says
/// what a page prints for a field, so the drawing, the Properties column and a check can never disagree.
/// </summary>
public static partial class FrameFields
{
    /// <summary>The variable of a page's own field: <c>{Sheet.Custom.Serial}</c>.</summary>
    public const string PagePrefix = "Sheet.Custom.";

    /// <summary>The variable of a project's own field: <c>{Project.Custom.Serial}</c>.</summary>
    public const string ProjectPrefix = "Project.Custom.";

    /// <summary>How an own field's project value is kept in <see cref="ProjectMeta.Properties"/>.</summary>
    public const string ProjectPropertyPrefix = "custom.";

    public const string Title = "Title";
    public const string DocumentType = "DocumentType";
    public const string SheetNumber = "SheetNumber";
    public const string DocumentNumber = "DocumentNumber";
    public const string Revision = "Revision";
    public const string DateOfIssue = "DateOfIssue";
    public const string LegalOwner = "LegalOwner";
    public const string ProjectName = "ProjectName";
    public const string ProjectDescription = "ProjectDescription";
    public const string Customer = "Customer";
    public const string Vehicle = "Vehicle";
    public const string CreatedBy = "CreatedBy";
    public const string CreatedDate = "CreatedDate";
    public const string CheckedBy = "CheckedBy";
    public const string CheckedDate = "CheckedDate";
    public const string ApprovedBy = "ApprovedBy";
    public const string ApprovedDate = "ApprovedDate";

    /// <summary>The fields dcad knows, in the order they are listed.</summary>
    public static ValueList<FrameField> Standard { get; } =
    [
        new() { Key = Title, Group = FieldGroup.Page, Variables = ["Sheet.Title", "Title", "Sheet.Description"], IsRequiredByIso = true },
        new() { Key = DocumentType, Group = FieldGroup.Page, Kind = FrameFieldKind.Choice, Variables = ["Sheet.Type", "DocumentType"], IsRequiredByIso = true },
        new() { Key = SheetNumber, Group = FieldGroup.Page, Owner = FieldOwner.Automatic, Variables = ["page", "Sheet.Number", "SheetNumber", "Sheet.Count", "Count"], IsRequiredByIso = true },
        new() { Key = DocumentNumber, Group = FieldGroup.Document, Owner = FieldOwner.ProjectThenPage, Variables = ["DocumentNumber"], ProjectVariables = ["Project.Number", "Proj.No"], IsRequiredByIso = true },
        new() { Key = Revision, Group = FieldGroup.Document, Owner = FieldOwner.ProjectThenPage, Variables = ["Revision"], ProjectVariables = ["Rev.Index", "Rev.Ix"] },
        new() { Key = DateOfIssue, Group = FieldGroup.Document, Owner = FieldOwner.ProjectThenPage, Kind = FrameFieldKind.Date, Variables = ["DateOfIssue", "Sheet.Date"], ProjectVariables = ["Rev.Date", "Rev.Dt"], IsRequiredByIso = true },
        new() { Key = LegalOwner, Group = FieldGroup.Project, Owner = FieldOwner.Project, Variables = ["Company", "LegalOwner"], IsRequiredByIso = true },
        new() { Key = ProjectName, Group = FieldGroup.Project, Owner = FieldOwner.Project, Variables = ["ProjectName"], ProjectVariables = ["Project.Name"] },
        new() { Key = ProjectDescription, Group = FieldGroup.Project, Owner = FieldOwner.Project, ProjectVariables = ["Project.Description"] },
        new() { Key = Customer, Group = FieldGroup.Project, Owner = FieldOwner.Project, Variables = ["Customer", "Cust."] },
        new() { Key = Vehicle, Group = FieldGroup.Project, Owner = FieldOwner.Project, Variables = ["Vehicle"] },
        new() { Key = CreatedBy, Group = FieldGroup.SignOff, Owner = FieldOwner.ProjectThenPage, Variables = ["CreatedBy", "Sheet.DrawnBy", "DrawnBy"], ProjectVariables = ["Project.Author", "Author"], IsRequiredByIso = true },
        new() { Key = CreatedDate, Group = FieldGroup.SignOff, Kind = FrameFieldKind.Date, Variables = ["CreatedDate"], DateOf = CreatedBy },
        new() { Key = CheckedBy, Group = FieldGroup.SignOff, Variables = ["CheckedBy", "Sheet.CheckedBy"] },
        new() { Key = CheckedDate, Group = FieldGroup.SignOff, Kind = FrameFieldKind.Date, Variables = ["CheckedDate"], DateOf = CheckedBy },
        new() { Key = ApprovedBy, Group = FieldGroup.SignOff, Owner = FieldOwner.ProjectThenPage, Variables = ["ApprovedBy", "Approved.By"], IsRequiredByIso = true },
        new() { Key = ApprovedDate, Group = FieldGroup.SignOff, Kind = FrameFieldKind.Date, Variables = ["ApprovedDate"], DateOf = ApprovedBy },
    ];

    /// <summary>The keys a page's value was once kept under beside its own.</summary>
    private static readonly Dictionary<string, string[]> OldPageKeys = new(StringComparer.Ordinal)
    {
        [CreatedBy] = ["DrawnBy"],
        [DateOfIssue] = ["Date"],
        [LegalOwner] = ["Company"],
    };

    private static readonly Dictionary<string, FrameField> ByPageVariable =
        Standard.SelectMany(f => f.Variables.Select(v => (v, f))).ToDictionary(x => x.v, x => x.f, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, FrameField> ByProjectVariable =
        Standard.SelectMany(f => f.ProjectVariables.Select(v => (v, f))).ToDictionary(x => x.v, x => x.f, StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"\{([^{}]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex ExpressionPattern();

    /// <summary>The standard field whose page value (or the project's behind it) <paramref name="variable"/> gives; null for any other.</summary>
    public static FrameField? ByVariable(string variable) => ByPageVariable.GetValueOrDefault(variable);

    /// <summary>The standard field a page's value under <paramref name="key"/> belongs to (an old key too); null for an own one.</summary>
    public static FrameField? OfPageKey(string key) =>
        Find(key) ?? Standard.FirstOrDefault(f => PageKeys(f).Contains(key, StringComparer.OrdinalIgnoreCase));

    /// <summary>Whether <paramref name="text"/> prints the value of <paramref name="field"/>.</summary>
    public static bool Prints(string? text, FrameField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return VariablesIn(text).Any(v => field.IsStandard
            ? (ByPageVariable.GetValueOrDefault(v) ?? ByProjectVariable.GetValueOrDefault(v))?.Key == field.Key
            : string.Equals(OwnKey(v).Key, field.Key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The standard field with this key; null for an own one.</summary>
    public static FrameField? Find(string key) => Standard.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>The variables <paramref name="text"/> names, alternatives apart (<c>{A|B|'text'}</c>); quoted texts are none.</summary>
    public static IEnumerable<string> VariablesIn(string? text) =>
        string.IsNullOrEmpty(text) ? [] : ExpressionPattern().Matches(text.Replace("{{", " ", StringComparison.Ordinal).Replace("}}", " ", StringComparison.Ordinal))
            .SelectMany(m => m.Groups[1].Value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Where(v => v[0] != '\'');

    /// <summary>
    /// The fields <paramref name="frame"/> prints, title blocks and its own texts together: the standard ones in their order, then the
    /// own ones as they are met. A field only read through the project's variable (<c>{Project.Number}</c>) is the project's here,
    /// since a page's own value would not be printed.
    /// </summary>
    public static IReadOnlyList<FrameField> Of(PlotFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        return Of([.. frame.TitleBlocks.SelectMany(p => p.Block.Elements), .. frame.Elements], [.. frame.TitleBlocks.SelectMany(p => p.Block.OwnFields)]);
    }

    /// <summary>The fields <paramref name="block"/> prints (<see cref="Of(PlotFrame)"/>).</summary>
    public static IReadOnlyList<FrameField> Of(TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return Of(block.Elements, block.OwnFields);
    }

    /// <summary>The fields ISO 7200 asks for that <paramref name="printed"/> lacks: a note for whoever draws the block.</summary>
    public static IReadOnlyList<FrameField> MissingOfIso(IEnumerable<FrameField> printed)
    {
        var keys = printed.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
        return [.. Standard.Where(f => f.IsRequiredByIso && !keys.Contains(f.Key))];
    }

    private static List<FrameField> Of(IEnumerable<FrameElement> elements, IReadOnlyList<FrameField> definitions)
    {
        var paged = new HashSet<string>(StringComparer.Ordinal);
        var projectOnly = new HashSet<string>(StringComparer.Ordinal);
        var own = new Dictionary<string, FrameField>(StringComparer.OrdinalIgnoreCase);
        foreach (var variable in elements.OfType<TextElement>().SelectMany(t => VariablesIn(t.Text)))
        {
            if (ByPageVariable.TryGetValue(variable, out var field))
            {
                paged.Add(field.Key);
            }
            else if (ByProjectVariable.TryGetValue(variable, out field))
            {
                projectOnly.Add(field.Key);
            }
            else if (OwnKey(variable) is var (key, owner) && key is not null)
            {
                own[key] = own.TryGetValue(key, out var met) ? met with { Owner = met.Owner == owner ? owner : FieldOwner.ProjectThenPage }
                    : (definitions.FirstOrDefault(d => string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase)) ?? new FrameField { Key = key }) with { Owner = owner };
            }
        }

        var fields = new List<FrameField>();
        foreach (var field in Standard)
        {
            if (paged.Contains(field.Key))
            {
                fields.Add(field);
            }
            else if (projectOnly.Contains(field.Key))
            {
                fields.Add(field with { Owner = FieldOwner.Project });
            }
        }

        fields.AddRange(own.Values);
        return fields;
    }

    private static (string? Key, FieldOwner Owner) OwnKey(string variable) =>
        variable.Length > PagePrefix.Length && variable.StartsWith(PagePrefix, StringComparison.OrdinalIgnoreCase) ? (variable[PagePrefix.Length..], FieldOwner.Page)
        : variable.Length > ProjectPrefix.Length && variable.StartsWith(ProjectPrefix, StringComparison.OrdinalIgnoreCase) ? (variable[ProjectPrefix.Length..], FieldOwner.Project)
        : (null, FieldOwner.Page);

    /// <summary>What <paramref name="sheet"/> prints for <paramref name="field"/>: its own value, else the project's; empty for none.</summary>
    public static string ValueOf(ProjectDocument? document, Sheet? sheet, FrameField field)
    {
        var own = PageValue(sheet, field);
        return own.Length > 0 ? own : ProjectValue(document, field);
    }

    /// <summary>The page's own value of <paramref name="field"/>; empty when it has none. (The type of a page is its
    /// <see cref="Sheet.Kind"/> by name; the page number is the number alone.)</summary>
    public static string PageValue(Sheet? sheet, FrameField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (sheet is null)
        {
            return string.Empty;
        }

        switch (field.Key)
        {
            case Title:
                return sheet.Title;
            case DocumentType:
                return sheet.Kind.ToString();
            case SheetNumber:
                return sheet.Number.ToString(CultureInfo.InvariantCulture);
        }

        return PageKeys(field).Select(key => Value(sheet.TitleBlock, key)).FirstOrDefault(v => v.Length > 0) ?? string.Empty;
    }

    /// <summary>The project's value of <paramref name="field"/>, printed where the page has none; empty for none.</summary>
    public static string ProjectValue(ProjectDocument? document, FrameField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (document is null)
        {
            return string.Empty;
        }

        var meta = document.Meta;
        var newest = document.Revisions.Count > 0 ? document.Revisions[^1] : null;
        return field.Key switch
        {
            ProjectName => meta.Name,
            ProjectDescription => meta.Description,
            CreatedBy => meta.Author,
            Revision => newest?.Rev ?? string.Empty,
            DateOfIssue => newest?.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            DocumentNumber => First(meta.Properties, "number", "Project.Number", "proj.no"),
            LegalOwner => Value(meta.Properties, "company"),
            Customer => Value(meta.Properties, "customer"),
            Vehicle => Value(meta.Properties, "vehicle"),
            ApprovedBy => Value(meta.Properties, "approvedBy"),
            _ => field.IsStandard ? string.Empty : First(meta.Properties, ProjectPropertyPrefix + field.Key, field.Key),
        };
    }

    /// <summary><paramref name="sheet"/> with <paramref name="value"/> as its own value of <paramref name="field"/>; an empty one takes it
    /// away, so the project's shows again. The title is written too; the type and the number are not typed as texts.</summary>
    public static Sheet WithPageValue(Sheet sheet, FrameField field, string? value)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(field);
        var text = value?.Trim() ?? string.Empty;
        if (field.Key is Title)
        {
            return sheet with { Title = text };
        }

        if (field.Key is DocumentType or SheetNumber)
        {
            throw new ArgumentException($"'{field.Key}' is not a text of the page.", nameof(field));
        }

        var values = sheet.TitleBlock;
        foreach (var key in values.Keys.Where(k => PageKeys(field).Contains(k, StringComparer.OrdinalIgnoreCase)).ToList())
        {
            values = values.Remove(key);
        }

        return sheet with { TitleBlock = text.Length == 0 ? values : values.SetItem(field.Key, text) };
    }

    private static string[] PageKeys(FrameField field) => OldPageKeys.TryGetValue(field.Key, out var old) ? [field.Key, .. old] : [field.Key];

    private static string First(ValueDictionary<string, string> values, params string[] keys) =>
        keys.Select(key => Value(values, key)).FirstOrDefault(v => v.Length > 0) ?? string.Empty;

    private static string Value(ValueDictionary<string, string> values, string key)
    {
        if (values.TryGetValue(key, out var exact))
        {
            return string.IsNullOrWhiteSpace(exact) ? string.Empty : exact;
        }

        foreach (var (k, v) in values)
        {
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(v) ? string.Empty : v;
            }
        }

        return string.Empty;
    }
}
