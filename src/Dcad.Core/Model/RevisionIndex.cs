// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

namespace Dcad.Core.Model;

/// <summary>CR-48: the index a revision gets after another: A, B … Z, AA; 1, 2; 01, 02; A1, A2.</summary>
public static class RevisionIndex
{
    public const string First = "A";

    /// <summary>The index after the newest revision of <paramref name="document"/> that no revision has yet.</summary>
    public static string NextOf(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var next = document.Revisions.Count > 0 ? After(document.Revisions[^1].Rev) : First;
        while (document.Revisions.Any(r => string.Equals(r.Rev, next, StringComparison.OrdinalIgnoreCase)))
        {
            next = After(next);
        }

        return next;
    }

    /// <summary>The index after <paramref name="index"/>: its last number or run of letters counts on, what is before it stays.</summary>
    public static string After(string? index)
    {
        var text = index?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return First;
        }

        var start = text.Length;
        if (char.IsAsciiDigit(text[^1]))
        {
            while (start > 0 && char.IsAsciiDigit(text[start - 1]))
            {
                start--;
            }

            var digits = text[start..];
            return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number < long.MaxValue
                ? text[..start] + (number + 1).ToString(CultureInfo.InvariantCulture).PadLeft(digits.Length, '0')
                : text + "1";
        }

        while (start > 0 && char.IsAsciiLetter(text[start - 1]))
        {
            start--;
        }

        return start == text.Length ? text + "1" : text[..start] + AfterLetters(text[start..]);
    }

    private static string AfterLetters(string letters)
    {
        var next = letters.ToCharArray();
        for (var i = next.Length - 1; i >= 0; i--)
        {
            if (next[i] is not ('Z' or 'z'))
            {
                next[i]++;
                return new string(next);
            }

            next[i] = next[i] == 'Z' ? 'A' : 'a';
        }

        return next[0] + new string(next); // Z → AA
    }
}
