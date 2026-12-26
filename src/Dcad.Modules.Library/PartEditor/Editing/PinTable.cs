// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>A line of a pin table as it was copied; empty where the table says nothing.</summary>
public sealed record PinTableRow(string Connector, string Pin, string Name, string Type, string MaxCurrent);

/// <summary>
/// CR-56: the pin table of a datasheet or a spreadsheet, read as it is copied. The headings say what the columns are; without headings the
/// numbers are the pins, what repeats before them the connector, and what follows the name, the type and the current.
/// </summary>
public static partial class PinTable
{
    /// <summary>Whether a copied text is a table: rows, or one row of several cells. A single word is typed into its field instead.</summary>
    public static bool IsTable(string? text) =>
        text?.Trim('\r', '\n', ' ') is { Length: > 0 } copied && (copied.Contains('\t', StringComparison.Ordinal) || copied.Contains('\n', StringComparison.Ordinal));

    /// <summary>The rows that have a pin, in their order.</summary>
    public static IReadOnlyList<PinTableRow> Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = Split(text);
        if (lines.Count == 0)
        {
            return [];
        }

        var width = lines.Max(l => l.Count);
        string Cell(IReadOnlyList<string> line, int column) => column >= 0 && column < line.Count ? line[column] : string.Empty;
        var columns = Headings(lines[0]);
        if (columns is not null)
        {
            lines = lines[1..];
        }
        else
        {
            columns = Guessed(lines, width, Cell);
        }

        var rows = new List<PinTableRow>();
        var connector = string.Empty;
        foreach (var line in lines)
        {
            // A connector written once stands for the rows under it (merged cells).
            connector = Cell(line, columns.Connector) is { Length: > 0 } named ? named : connector;
            if (Cell(line, columns.Pin) is { Length: > 0 } pin)
            {
                rows.Add(new PinTableRow(connector, pin, Cell(line, columns.Name), Cell(line, columns.Type), Cell(line, columns.Current)));
            }
        }

        return rows;
    }

    private sealed record Columns(int Connector, int Pin, int Name, int Type, int Current);

    private static List<IReadOnlyList<string>> Split(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Where(l => l.Trim().Length > 0).ToList();
        IEnumerable<IReadOnlyList<string>> cells =
            lines.Exists(l => l.Contains('\t', StringComparison.Ordinal)) ? lines.Select(l => l.Split('\t'))
            : lines.TrueForAll(l => l.Contains(';', StringComparison.Ordinal)) ? lines.Select(l => l.Split(';'))
            : lines.Exists(l => Gap().IsMatch(l.Trim())) ? lines.Select(l => Gap().Split(l.Trim()))
            : lines.Select(l => l.Trim().Split(' ', 2)); // copied out of a PDF: the pin, then its name
        return [.. cells.Select(l => (IReadOnlyList<string>)[.. l.Select(c => c.Trim().Trim('"').Trim())])];
    }

    /// <summary>The columns the first line names; null when it is a line of data.</summary>
    private static Columns? Headings(IReadOnlyList<string> line)
    {
        var words = line.Select(c => SymbolStarts.WithoutAccents(c).ToLowerInvariant()).ToList();
        int Find(params string[] starts) => words.FindIndex(w => starts.Any(s => w.StartsWith(s, StringComparison.Ordinal)));
        if (words.Exists(w => w.Length > 0 && w.All(char.IsAsciiDigit)))
        {
            return null; // a number is no heading
        }

        var name = Find("name", "pin name", "signal", "description", "designation", "label", "ten", "tin hieu", "mo ta");
        var type = Find("type", "function", "kind", "i/o", "io type", "loai", "chuc nang");
        if (name < 0)
        {
            (name, type) = (type, -1);
        }

        var pin = words.FindIndex(w => words.IndexOf(w) != name && (w is "no" or "no." or "nr" or "nr." or "#" or "stt" || w.StartsWith("pin", StringComparison.Ordinal)
            || w.StartsWith("chan", StringComparison.Ordinal) || w.StartsWith("terminal", StringComparison.Ordinal) || w.StartsWith("cavity", StringComparison.Ordinal)
            || w.StartsWith("contact", StringComparison.Ordinal)));
        return pin < 0 ? null : new Columns(Find("connector", "conn", "plug", "port", "giac"), pin, name, type, Find("max", "current", "dong", "amp"));
    }

    private static Columns Guessed(List<IReadOnlyList<string>> lines, int width, Func<IReadOnlyList<string>, int, string> cell)
    {
        List<string> Of(int column) => [.. lines.Select(l => cell(l, column)).Where(c => c.Length > 0)];
        bool All(int column, Regex form) => Of(column) is { Count: > 0 } cells && cells.TrueForAll(form.IsMatch);
        int Different(int column) => Of(column).Distinct(StringComparer.Ordinal).Count();
        var numbers = Enumerable.Range(0, width).Where(c => All(c, Number())).OrderByDescending(Different).ToList();
        var pin = numbers.Count > 0 ? numbers[0] : Enumerable.Range(0, width).Where(c => All(c, PinLike())).DefaultIfEmpty(0).First();
        var connector = Enumerable.Range(0, pin).Where(c => All(c, PinLike()) && Different(c) * 2 <= lines.Count).DefaultIfEmpty(-1).First();
        var rest = Enumerable.Range(0, width).Where(c => c != pin && c != connector && Of(c).Count > 0).ToList();
        return new Columns(connector, pin, rest.Count > 0 ? rest[0] : -1, rest.Count > 1 ? rest[1] : -1, rest.Count > 2 ? rest[2] : -1);
    }

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Gap();

    [GeneratedRegex(@"^\d{1,4}$")]
    private static partial Regex Number();

    [GeneratedRegex(@"^([A-Za-z]{0,4}[.\-]?\d{1,4}[A-Za-z]?|[A-Za-z]|[A-Za-z]\w{0,5}[.:]\w{1,4})$")]
    private static partial Regex PinLike();
}
