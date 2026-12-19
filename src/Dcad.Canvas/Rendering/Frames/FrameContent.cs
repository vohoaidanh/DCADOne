// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering.Frames;

/// <summary>
/// CR-34 / CR-35: what the expressions of a frame's texts mean for one page - the project, the page, the print language's captions.
/// One place decides how a text is made, so the screen, a PDF and the preview of the plot frame editor read the same.
/// <para>
/// An expression is text with <c>{variables}</c> (<see cref="VariableResolver"/>: <c>{Project.Name}</c>, <c>{Sheet.Number}</c>, ...)
/// and the frame's own: <c>{page}</c> ("Page 2 / 7"), <c>{caption.Revision}</c> (a translated fixed text), <c>{Revision[1].Rev}</c> (a
/// field of a revision, <c>[1]</c> the newest; <c>Rev</c>, <c>Date</c>, <c>Author</c>, <c>Description</c>; empty when the project has
/// fewer). <c>{a|b|'text'}</c> is the first of them that has a value, a quoted one being itself, so a title block says "what the page
/// was given, else what the project has, else this".
/// </para>
/// </summary>
public sealed partial class FrameContent(ProjectDocument? document, Sheet sheet, TitleBlockCaptions captions, DateTimeOffset? now = null)
{
    private const string UnknownMark = "?{";

    /// <summary>
    /// The expressions a frame's text is usually made of, in the order a picker offers them (the plot frame editor's field picker).
    /// Every one is resolved here or by <see cref="VariableResolver"/>; a name added to either is added to this list.
    /// </summary>
    public static IReadOnlyList<string> Suggestions { get; } =
    [
        "{ProjectName}", "{Project.Description}", "{Company}", "{Customer}", "{Vehicle}",
        "{Sheet.Title}", "{Sheet.Type}", "{Sheet.Number}", "{page}", "{Sheet.Count}",
        "{DocumentNumber}", "{Revision}", "{DateOfIssue}", "{Date}",
        "{CreatedBy}", "{CreatedDate}", "{CheckedBy}", "{CheckedDate}", "{ApprovedBy}", "{ApprovedDate}",
        "{Revision[1].Rev}", "{Revision[1].Date}", "{Revision[1].Author}", "{Revision[1].Description}",
    ];

    /// <summary>CR-46: the fields the frame drawn defines itself: their captions are their names.</summary>
    public IReadOnlyList<FrameField> OwnFields { get; init; } = [];

    /// <summary>CR-36 e: texts stay as they are written, expressions and all.</summary>
    public bool ShowExpressions { get; init; }

    public ProjectDocument? Document { get; } = document;

    public Sheet Sheet { get; } = sheet ?? throw new ArgumentNullException(nameof(sheet));

    public TitleBlockCaptions Captions { get; } = captions ?? throw new ArgumentNullException(nameof(captions));

    [GeneratedRegex(@"^Revision\[(\d{1,4})\]\.(Rev|Date|Author|Description)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RevisionPattern();

    /// <summary>The text of <paramref name="expression"/> (or the expression itself, <see cref="ShowExpressions"/>).</summary>
    public string Evaluate(string? expression) => ShowExpressions ? expression ?? string.Empty : VariableResolver.Resolve(expression, Document, Sheet, now, Lookup);

    private string? Lookup(string name)
    {
        if (!name.Contains('|', StringComparison.Ordinal))
        {
            return Literal(name) ?? Own(name);
        }

        foreach (var alternative in name.Split('|', StringSplitOptions.TrimEntries))
        {
            var value = Literal(alternative) ?? Own(alternative) ?? Standard(alternative);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }

    /// <summary>The text of a quoted alternative (<c>'text'</c>); null for any other.</summary>
    private static string? Literal(string alternative) =>
        alternative.Length >= 2 && alternative[0] == '\'' && alternative[^1] == '\'' ? alternative[1..^1] : null;

    /// <summary>The variables of a frame; null for any other (the standard resolver's).</summary>
    private string? Own(string name)
    {
        if (name.Equals("page", StringComparison.OrdinalIgnoreCase))
        {
            return Captions.Page(Sheet.Number, Document?.Sheets.Count ?? 1);
        }

        // The type of the page in the drawing's language, unless the page was given words of its own.
        if (FrameFields.ByVariable(name)?.Key == FrameFields.DocumentType && !Sheet.TitleBlock.ContainsKey(FrameFields.DocumentType))
        {
            return Captions.Text("Kind" + Sheet.Kind);
        }

        if (name.StartsWith("caption.", StringComparison.OrdinalIgnoreCase))
        {
            var key = name["caption.".Length..];
            return OwnFields.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase))?.NameFor(Captions.Language).ToUpperInvariant() ?? Captions.Text(key);
        }

        return RevisionPattern().Match(name) is { Success: true } match ? RevisionField(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), match.Groups[2].Value) : null;
    }

    private string RevisionField(int fromNewest, string field)
    {
        var revisions = Document?.Revisions;
        if (revisions is null || fromNewest < 1 || fromNewest > revisions.Count)
        {
            return string.Empty;
        }

        var revision = revisions[revisions.Count - fromNewest];
        return field.ToLowerInvariant() switch
        {
            "rev" => revision.Rev,
            "date" => revision.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            "author" => revision.Author,
            _ => revision.Description,
        };
    }

    private string Standard(string name)
    {
        var value = VariableResolver.Resolve("{" + name + "}", Document, Sheet, now);
        return value.StartsWith(UnknownMark, StringComparison.Ordinal) ? string.Empty : value;
    }
}
