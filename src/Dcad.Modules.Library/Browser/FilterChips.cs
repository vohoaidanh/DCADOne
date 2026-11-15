// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.Modules.Library.Browser;

/// <summary>
/// D-100: a filter chip of the Library page - a search term (<c>status:complete</c>, <c>cat:relay</c>,
/// <c>is:attention</c>) shown as a button that is on while the search holds it. The chips of one group exclude each
/// other (one status, one category), so the search never asks for two at once.
/// </summary>
public sealed partial class FilterChip(string label, string token, string group, string tone = "") : ObservableObject
{
    [ObservableProperty]
    private bool _isOn;

    public string Label { get; } = label;

    public string Token { get; } = token;

    public string Group { get; } = group;

    /// <summary>CR-17: the colour of the chip's dot - <c>ok</c>, <c>warn</c>, <c>err</c> or none.</summary>
    public string Tone { get; } = tone;

    public bool IsOk => Tone == "ok";

    public bool IsWarn => Tone == "warn";

    public bool IsErr => Tone == "err";
}

/// <summary>D-100: the chips' terms in the search text, plain C#.</summary>
public static class FilterChips
{
    /// <summary>The search text with <paramref name="chip"/>'s term added - and the other terms of its group taken out -
    /// or, when it is there, taken out.</summary>
    public static string Toggle(string text, FilterChip chip, IEnumerable<FilterChip> all)
    {
        ArgumentNullException.ThrowIfNull(chip);
        ArgumentNullException.ThrowIfNull(all);
        var terms = Terms(text);
        if (terms.Contains(chip.Token, StringComparer.OrdinalIgnoreCase))
        {
            return string.Join(' ', terms.Where(t => !string.Equals(t, chip.Token, StringComparison.OrdinalIgnoreCase)));
        }

        var sameGroup = all.Where(c => c.Group == chip.Group).Select(c => c.Token).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return string.Join(' ', terms.Where(t => !sameGroup.Contains(t)).Append(chip.Token));
    }

    /// <summary>Whether the search holds the chip's term.</summary>
    public static bool Holds(string text, FilterChip chip)
    {
        ArgumentNullException.ThrowIfNull(chip);
        return Terms(text).Contains(chip.Token, StringComparer.OrdinalIgnoreCase);
    }

    private static List<string> Terms(string? text) =>
        [.. (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
}
