// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Whose value a <see cref="FrameField"/> is (CR-46).</summary>
public enum FieldOwner
{
    /// <summary>Each page has its own.</summary>
    Page = 0,

    /// <summary>The project's, the same on every page.</summary>
    Project = 1,

    /// <summary>The project's, unless the page has its own.</summary>
    ProjectThenPage = 2,

    /// <summary>Worked out (the page of the pages); nobody types it.</summary>
    Automatic = 3,
}

/// <summary>How the value of a <see cref="FrameField"/> is typed.</summary>
public enum FrameFieldKind
{
    Text = 0,
    Date = 1,
    Choice = 2,
}

/// <summary>Where a list of fields shows a <see cref="FrameField"/>.</summary>
public enum FieldGroup
{
    Own = 0,
    Page = 1,
    Document = 2,
    Project = 3,
    SignOff = 4,
}

/// <summary>
/// CR-46: one thing a plot frame can print and somebody fills in - the drawing number, who checked the page, a company's "Serial no.
/// from". The standard ones are <see cref="FrameFields.Standard"/>; a title block defines the others it prints
/// (<see cref="TitleBlock.OwnFields"/>), so they go with it into every project. Which fields a page has is never stored:
/// <see cref="FrameFields.Of"/> reads them off the frame's expressions.
/// </summary>
public sealed record FrameField
{
    /// <summary>The key the page's value is kept under in <see cref="Sheet.TitleBlock"/> (an own field's project value is
    /// <c>custom.{Key}</c> in <see cref="ProjectMeta.Properties"/>).</summary>
    public required string Key { get; init; }

    /// <summary>An own field's name by two-letter language code; a standard field is named by the app.</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    public FieldOwner Owner { get; init; } = FieldOwner.Page;

    public FrameFieldKind Kind { get; init; } = FrameFieldKind.Text;

    /// <summary>What can be picked when <see cref="Kind"/> is <see cref="FrameFieldKind.Choice"/>.</summary>
    public ValueList<string> Choices { get; init; } = [];

    // What follows is only said of the standard fields and is in no file.

    public FieldGroup Group { get; init; } = FieldGroup.Own;

    /// <summary>The expression variables that give the page's value, or the project's where the page has none.</summary>
    public ValueList<string> Variables { get; init; } = [];

    /// <summary>The expression variables that give the project's value whatever the page says.</summary>
    public ValueList<string> ProjectVariables { get; init; } = [];

    /// <summary>The sign-off this is the date of (<c>CreatedBy</c>), shown on one row with it; null for none.</summary>
    public string? DateOf { get; init; }

    /// <summary>ISO 7200 asks for it in every title block.</summary>
    public bool IsRequiredByIso { get; init; }

    public bool IsStandard => Group != FieldGroup.Own;

    /// <summary>The expression a title block prints the field with.</summary>
    public string Expression => IsStandard ? "{" + (Variables.Count > 0 ? Variables[0] : ProjectVariables[0]) + "}"
        : Owner switch
        {
            FieldOwner.Project => "{" + FrameFields.ProjectPrefix + Key + "}",
            FieldOwner.ProjectThenPage => "{" + FrameFields.PagePrefix + Key + "|" + FrameFields.ProjectPrefix + Key + "}",
            _ => "{" + FrameFields.PagePrefix + Key + "}",
        };

    /// <summary>An own field's name in <paramref name="language"/>: that one, else English, else the key.</summary>
    public string NameFor(string? language)
    {
        var code = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim().ToLowerInvariant();
        return Names.TryGetValue(code, out var own) && own.Length > 0 ? own
            : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
            : Key;
    }
}
