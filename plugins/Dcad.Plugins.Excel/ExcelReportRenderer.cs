// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using ClosedXML.Excel;
using Dcad.Sdk.Reports;

namespace Dcad.Plugins.Excel;

/// <summary>
/// RP-05 xlsx: one workbook, a sheet per report named by its title - header row bold, frozen and filtered, numbers as
/// numbers, columns fitted (at most 60 characters) - and a last sheet *Info* (project, number, revision, export time in
/// ISO 8601, dcad version).
/// </summary>
public sealed class ExcelReportRenderer : IReportRenderer
{
    public const string RendererId = "xlsx";

    private const int MaxWidth = 60;

    private const int MaxSheetName = 31;

    public string Id => RendererId;

    public string Extension => ".xlsx";

    public bool OneFilePerReport => false;

    public string Name(CultureInfo culture) => ReportText.Get("FormatXlsx", culture);

    public void Write(Stream stream, IReadOnlyList<LocalizedReport> reports, ReportInfo info)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(reports);
        ArgumentNullException.ThrowIfNull(info);
        var culture = ReportText.CultureOf(info.Language);
        using var workbook = new XLWorkbook();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var report in reports)
        {
            WriteReport(workbook.Worksheets.Add(SheetName(report.Title, names)), report);
        }

        WriteInfo(workbook.Worksheets.Add(SheetName(ReportText.Get("Info", culture), names)), info, culture);
        workbook.SaveAs(stream);
    }

    private static void WriteReport(IXLWorksheet sheet, LocalizedReport report)
    {
        var columns = report.Headers.Count;
        var widths = new int[columns];
        for (var c = 0; c < columns; c++)
        {
            sheet.Cell(1, c + 1).Value = report.Headers[c];
            widths[c] = report.Headers[c].Length;
        }

        for (var r = 0; r < report.Table.Rows.Count; r++)
        {
            var row = report.Table.Rows[r];
            for (var c = 0; c < columns && c < row.Count; c++)
            {
                var cell = sheet.Cell(r + 2, c + 1);
                cell.Value = row[c] switch
                {
                    null => Blank.Value,
                    double number => number,
                    int count => count,
                    bool yes => yes ? report.Yes : report.No,
                    var other => Convert.ToString(other, CultureInfo.InvariantCulture) ?? string.Empty,
                };
                widths[c] = Math.Max(widths[c], cell.GetFormattedString().Length);
            }
        }

        if (columns == 0)
        {
            return;
        }

        sheet.Range(1, 1, 1, columns).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, 1, report.Table.Rows.Count + 1, columns).SetAutoFilter();
        for (var c = 0; c < columns; c++)
        {
            sheet.Column(c + 1).Width = Math.Clamp(widths[c] + 2, 6, MaxWidth);
        }
    }

    private static void WriteInfo(IXLWorksheet sheet, ReportInfo info, CultureInfo culture)
    {
        (string Key, string? Value)[] rows =
        [
            ("InfoProject", info.Project),
            ("InfoNumber", info.Number),
            ("InfoRevision", info.Revision),
            ("InfoExported", info.ExportedAt.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture)),
            ("InfoApp", info.AppVersion),
        ];
        var width = 0;
        for (var r = 0; r < rows.Length; r++)
        {
            var caption = ReportText.Get(rows[r].Key, culture);
            sheet.Cell(r + 1, 1).Value = caption;
            sheet.Cell(r + 1, 1).Style.Font.Bold = true;
            sheet.Cell(r + 1, 2).Value = rows[r].Value ?? string.Empty;
            width = Math.Max(width, caption.Length);
        }

        sheet.Column(1).Width = width + 2;
        sheet.Column(2).Width = Math.Min(MaxWidth, Math.Max(12, rows.Max(r => r.Value?.Length ?? 0) + 2));
    }

    /// <summary>A sheet name Excel takes: no <c>: \ / ? * [ ]</c>, at most 31 characters, unique in the workbook.</summary>
    private static string SheetName(string title, HashSet<string> taken)
    {
        // A slash reads as a dash ("I/O list" → "I-O list"); the other characters Excel refuses become "_".
        var name = new string([.. title.Select(c => c is '\\' or '/' ? '-' : c is ':' or '?' or '*' or '[' or ']' ? '_' : c)]).Trim('\'', ' ');
        if (name.Length == 0)
        {
            name = "Sheet";
        }

        name = name.Length > MaxSheetName ? name[..MaxSheetName] : name;
        var unique = name;
        for (var i = 2; !taken.Add(unique); i++)
        {
            var suffix = $" ({i})";
            unique = (name.Length + suffix.Length > MaxSheetName ? name[..(MaxSheetName - suffix.Length)] : name) + suffix;
        }

        return unique;
    }
}
