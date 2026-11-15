// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;

namespace Dcad.Sdk.Reports;

/// <summary>
/// RP-05 CSV, built in (the shell and the CLI write it without a plugin): one file per report, UTF-8 with a BOM, CRLF,
/// RFC 4180 quoting; numbers with '.' whatever the language, a yes / no in the report's words.
/// </summary>
public sealed class CsvReportRenderer : IReportRenderer
{
    public const string RendererId = "csv";

    /// <param name="separator">',' ';' or a tab; <see cref="SeparatorFor"/> gives the one of a language.</param>
    public CsvReportRenderer(char separator = ',')
    {
        if (separator is '"' or '\r' or '\n')
        {
            throw new ArgumentOutOfRangeException(nameof(separator), separator, "A CSV separator cannot be a quote or a line break.");
        }

        Separator = separator;
    }

    public char Separator { get; }

    public string Id => RendererId;

    public string Extension => ".csv";

    public bool OneFilePerReport => true;

    /// <summary>The separator a spreadsheet of that language reads by default: ';' where ',' is the decimal mark (vi).</summary>
    public static char SeparatorFor(string? language) =>
        ReportText.CultureOf(language).NumberFormat.NumberDecimalSeparator == "," ? ';' : ',';

    public string Name(CultureInfo culture) => ReportText.Get("FormatCsv", culture);

    public void Write(Stream stream, IReadOnlyList<LocalizedReport> reports, ReportInfo info)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(reports);
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true) { NewLine = "\r\n" };
        foreach (var report in reports)
        {
            WriteLine(writer, report.Headers);
            foreach (var row in report.Table.Rows)
            {
                WriteLine(writer, row.Select(cell => Text(cell, report)));
            }
        }
    }

    private void WriteLine(StreamWriter writer, IEnumerable<string> cells)
    {
        var first = true;
        foreach (var cell in cells)
        {
            if (!first)
            {
                writer.Write(Separator);
            }

            first = false;
            writer.Write(Quote(cell));
        }

        writer.WriteLine();
    }

    private string Quote(string cell) =>
        cell.IndexOfAny([Separator, '"', '\r', '\n']) < 0 ? cell : "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Text(object? cell, LocalizedReport report) => cell switch
    {
        null => string.Empty,
        bool value => value ? report.Yes : report.No,
        IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
        _ => cell.ToString() ?? string.Empty,
    };
}
