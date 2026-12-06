// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Reflection;
using System.Resources;
using Dcad.Canvas.Rendering;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.Sdk.Library;

namespace Dcad.Sdk.Reports;

/// <summary>
/// RP-05: report titles, column headers and category names in the language of an export - chosen per export (the
/// project's print language by default), never the UI's. A report or column dcad does not know (a plugin's) keeps its
/// id or key; one copy for the shell, every module, plugin and the CLI.
/// </summary>
public static class ReportText
{
    private static readonly ResourceManager Resources = new("Dcad.Sdk.Resources.ReportStrings", typeof(ReportText).Assembly);

    /// <summary>The culture of a language code ("vi", "en"); null or unknown → English.</summary>
    public static CultureInfo CultureOf(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return CultureInfo.InvariantCulture;
        }

        try
        {
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    /// <summary>A string of this class's table in <paramref name="culture"/>, e.g. "Info" or "FormatXlsx".</summary>
    public static string Get(string key, CultureInfo culture) => Resources.GetString(key, culture) ?? key;

    /// <summary>The title of the report <paramref name="reportId"/>, e.g. "Bảng vật tư".</summary>
    public static string Title(string reportId, CultureInfo culture) => Resources.GetString("Title_" + reportId, culture) ?? reportId;

    /// <summary>CR-31: the name of an I/O channel kind, e.g. "Ra high-side".</summary>
    public static string KindName(IoKind kind, CultureInfo culture) => Resources.GetString("IoKind_" + kind, culture) ?? kind.ToString();

    /// <summary>CR-31: the name of an I/O channel status, e.g. "Quá định mức".</summary>
    public static string StatusName(Engine.Electrical.IoStatus status, CultureInfo culture) =>
        Resources.GetString("IoStatus_" + status, culture) ?? status.ToString();

    /// <summary>CR-31: the name of a bus kind, e.g. "CAN FD".</summary>
    public static string BusName(BusKind kind, CultureInfo culture) => Resources.GetString("BusKind_" + kind, culture) ?? kind.ToString();

    /// <summary>The header of the column <paramref name="key"/>, e.g. "Ký hiệu".</summary>
    public static string Header(string key, CultureInfo culture) => Resources.GetString("Column_" + key, culture) ?? key;

    /// <summary>
    /// <paramref name="table"/> in <paramref name="language"/>: its title, headers, yes / no, and the product group cells named
    /// from <paramref name="catalog"/>'s groups.
    /// </summary>
    public static LocalizedReport Localize(ReportTable table, string? language, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(catalog);
        var culture = CultureOf(language);
        var category = table.ColumnIndex("category");
        if (category >= 0)
        {
            table = table with
            {
                Rows = [.. table.Rows.Select(row => row[category] is string value && ProductGroupId.TryParse(value, out var parsed)
                    ? (IReadOnlyList<object?>)[.. row.Select((cell, i) => i == category ? CategoryNames.InLanguage(catalog, parsed, culture) : cell)]
                    : row)],
            };
        }

        // CR-31: kinds, statuses and buses are held as their enum names; named here in the export's language.
        foreach (var (column, prefix) in new[] { ("kind", "IoKind_"), ("status", "IoStatus_"), ("bus", "BusKind_") })
        {
            var index = table.ColumnIndex(column);
            if (index >= 0)
            {
                table = table with
                {
                    Rows = [.. table.Rows.Select(row => row[index] is string { Length: > 0 } value
                        ? (IReadOnlyList<object?>)[.. row.Select((cell, i) => i == index ? Resources.GetString(prefix + value, culture) ?? value : cell)]
                        : row)],
                };
            }
        }

        return new LocalizedReport(table, Title(table.Id, culture), [.. table.Columns.Select(c => Header(c.Key, culture))])
        {
            Yes = Get("Yes", culture),
            No = Get("No", culture),
        };
    }

    /// <summary>What an export of <paramref name="document"/> says about itself: number and revision as the title block
    /// shows them.</summary>
    public static ReportInfo InfoOf(ProjectDocument document, DateTimeOffset exportedAt, string? language)
    {
        ArgumentNullException.ThrowIfNull(document);
        static string? Text(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
        var version = typeof(ReportText).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        return new ReportInfo(
            document.Meta.Name,
            Text(VariableResolver.Resolve("{Project.Number}", document, null, exportedAt)),
            Text(VariableResolver.Resolve("{Rev.Index}", document, null, exportedAt)),
            exportedAt,
            plus > 0 ? version[..plus] : version,
            string.IsNullOrWhiteSpace(language) ? "en" : language);
    }
}
