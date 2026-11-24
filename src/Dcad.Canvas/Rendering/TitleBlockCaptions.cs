// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// The fixed texts of the title block in one language (RP-01, Q11): the print language of the project
/// (<c>PrintSettings.Language</c>) or the one an export chooses - never the UI's, so a drawing reads the same on every
/// screen and on paper. From <c>Resources/PrintStrings.resx</c> (en) and its vi satellite.
/// </summary>
public sealed record TitleBlockCaptions
{
    private static readonly ResourceManager Resources = new("Dcad.Canvas.Resources.PrintStrings", typeof(TitleBlockCaptions).Assembly);

    public required string Language { get; init; }

    public required string LegalOwner { get; init; }

    public required string Revision { get; init; }

    public required string Date { get; init; }

    public required string Project { get; init; }

    public required string Title { get; init; }

    public required string DrawnBy { get; init; }

    public required string CheckedBy { get; init; }

    public required string DocumentNumber { get; init; }

    public required string Customer { get; init; }

    public required string Sheet { get; init; }

    /// <summary>"Page {0} / {1}": the page number and the page count.</summary>
    public required string PageOf { get; init; }

    /// <summary>The title of a page that has none.</summary>
    public required string DefaultTitle { get; init; }

    /// <summary>The captions of <paramref name="language"/> ("vi", "en"); a language without its own texts gets English.</summary>
    public static TitleBlockCaptions For(string? language)
    {
        var culture = CultureOf(language);
        string Get(string key) => Resources.GetString(key, culture) ?? key;
        return new TitleBlockCaptions
        {
            Language = culture.TwoLetterISOLanguageName,
            LegalOwner = Get(nameof(LegalOwner)),
            Revision = Get(nameof(Revision)),
            Date = Get(nameof(Date)),
            Project = Get(nameof(Project)),
            Title = Get(nameof(Title)),
            DrawnBy = Get(nameof(DrawnBy)),
            CheckedBy = Get(nameof(CheckedBy)),
            DocumentNumber = Get(nameof(DocumentNumber)),
            Customer = Get(nameof(Customer)),
            Sheet = Get(nameof(Sheet)),
            PageOf = Get(nameof(PageOf)),
            DefaultTitle = Get(nameof(DefaultTitle)),
        };
    }

    /// <summary>The fixed text named <paramref name="key"/> in this language ("Revision", "Author", ...); the key itself when
    /// there is none, so a misspelt key shows as what it is (CR-34: a template cell names its caption).</summary>
    public string Text(string key) => Resources.GetString(key, CultureOf(Language)) ?? key;

    public string Page(int number, int count) =>
        string.Format(CultureInfo.InvariantCulture, PageOf, number, count);

    private static CultureInfo CultureOf(string? language)
    {
        try
        {
            return string.IsNullOrWhiteSpace(language) ? CultureInfo.GetCultureInfo("en") : CultureInfo.GetCultureInfo(language.Trim());
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.GetCultureInfo("en");
        }
    }
}
