// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

public enum PartCheckSeverity
{
    Warning,
    Error,
}

/// <summary>One line of the Checks pane (PE-08): <see cref="Field"/> names what a click focuses ("mpn", "pins").</summary>
public sealed record PartCheck(PartCheckSeverity Severity, string Code, string Message, string? Field = null);

/// <summary>More checks than the validator's, by data or by service (D-79: a category's property set; the library's
/// pre-checks) - a new rule is one more source, not an editor change.</summary>
public interface IPartCheckSource
{
    IEnumerable<PartCheck> Check(Part part);
}

/// <summary>The checks of a draft: the validator's errors (messages localized by code, else its English text), what is
/// missing for Complete as warnings, then every extra source's.</summary>
public static class PartChecks
{
    /// <summary>The checks of a whole draft: the part's, then each symbol it owns (the bundled library's rules,
    /// <see cref="SymbolValidator"/>), then its maps against those symbols.</summary>
    public static IReadOnlyList<PartCheck> Of(ComponentDraft draft, IEnumerable<IPartCheckSource>? sources = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var checks = new List<PartCheck>(Of(draft.Part, sources));
        foreach (var symbol in draft.Symbols.Values)
        {
            checks.AddRange(SymbolValidator.Validate(symbol).Select(e => new PartCheck(PartCheckSeverity.Error, e.Code, e.Message, "symbols")));
        }

        var owned = draft.Part with { SymbolMaps = [.. draft.Part.SymbolMaps.Where(m => draft.Symbols.ContainsKey(m.Symbol))] };
        checks.AddRange(SymbolValidator.CheckMaps(owned, id => draft.Symbols.GetValueOrDefault(id))
            .Select(e => new PartCheck(PartCheckSeverity.Error, e.Code, e.Message, "symbols")));
        return [.. checks.OrderByDescending(c => c.Severity)];
    }

    public static IReadOnlyList<PartCheck> Of(Part part, IEnumerable<IPartCheckSource>? sources = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        var report = PartValidator.Validate(part);
        var checks = new List<PartCheck>();
        checks.AddRange(report.Errors.Select(e => new PartCheck(PartCheckSeverity.Error, e.Code, Localized(e.Code, e.Message), FieldOf(e.Code))));
        if (string.IsNullOrWhiteSpace(part.Manufacturer))
        {
            checks.Add(new PartCheck(PartCheckSeverity.Error, "PART_MAKER_EMPTY", LibraryStrings.CheckMakerEmpty, "maker"));
        }

        checks.AddRange(report.Missing.Select(m => new PartCheck(PartCheckSeverity.Warning, "PART_MISSING", LibraryStrings.Format(LibraryStrings.CheckMissing, m))));
        foreach (var source in sources ?? [])
        {
            checks.AddRange(source.Check(part));
        }

        return [.. checks.OrderByDescending(c => c.Severity)];
    }

    // PE-08: the validator's codes the editor says in the UI language; another code shows the validator's text.
    private static string Localized(string code, string english) => code switch
    {
        "PART_ID_EMPTY" => LibraryStrings.CheckIdEmpty,
        "PART_MPN_EMPTY" => LibraryStrings.CheckMpnEmpty,
        "PART_CATEGORY_EMPTY" => LibraryStrings.CheckCategoryEmpty,
        _ => english,
    };

    private static string? FieldOf(string code) => code switch
    {
        "PART_ID_EMPTY" => "id",
        "PART_MPN_EMPTY" => "mpn",
        "PART_CATEGORY_EMPTY" => "category",
        _ when code.StartsWith("PART_PORT", StringComparison.Ordinal) || code.StartsWith("PART_PIN", StringComparison.Ordinal) => "pins",
        _ when code.StartsWith("PART_LINK", StringComparison.Ordinal) => "links",
        _ when code.StartsWith("PART_SYMBOL", StringComparison.Ordinal) => "symbols",
        _ => null,
    };
}
