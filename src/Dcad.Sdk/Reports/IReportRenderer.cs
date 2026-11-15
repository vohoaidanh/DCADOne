// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Engine.Reports;

namespace Dcad.Sdk.Reports;

/// <summary>
/// RP-05 (CORE-F7): writes report tables in one file format. CSV is built in (<see cref="CsvReportRenderer"/>); a plugin
/// adds a format through <c>IPluginRegistry.ReportRenderers</c> (the Excel plugin adds xlsx). A renderer is stateless:
/// the same object writes every export.
/// </summary>
public interface IReportRenderer
{
    /// <summary>Unique among renderers, e.g. "xlsx".</summary>
    string Id { get; }

    /// <summary>The file extension with its dot, e.g. ".xlsx".</summary>
    string Extension { get; }

    /// <summary>True when every report goes to a file of its own (CSV): <see cref="Write"/> is then called once per
    /// report, each time with that one.</summary>
    bool OneFilePerReport { get; }

    /// <summary>The format as a dialog lists it, e.g. "Excel workbook (.xlsx)".</summary>
    string Name(CultureInfo culture);

    /// <summary>Writes <paramref name="reports"/> (already in the chosen language) to <paramref name="stream"/>; the caller
    /// owns the stream and the file.</summary>
    void Write(Stream stream, IReadOnlyList<LocalizedReport> reports, ReportInfo info);
}

/// <summary>A report in the language of an export: the table (category cells already named in that language), its
/// title, a header per column and the words for a yes / no cell.</summary>
public sealed record LocalizedReport(ReportTable Table, string Title, IReadOnlyList<string> Headers)
{
    public string Yes { get; init; } = "yes";

    public string No { get; init; } = "no";
}

/// <summary>What an export says about itself (the xlsx *Info* sheet): the project, when, and by which dcad.</summary>
public sealed record ReportInfo(string Project, string? Number, string? Revision, DateTimeOffset ExportedAt, string AppVersion, string Language);
