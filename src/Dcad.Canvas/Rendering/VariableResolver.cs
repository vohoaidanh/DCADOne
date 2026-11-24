// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering;

/// <summary>
/// Resolves text variables like {Project.Name}, {Sheet.Number}, {Date} in text notes and title blocks (TX-09, TB-06).
/// Pure function. Unknown variables render as ?{name}. Escaping: {{ and }} become { and }.
/// </summary>
public static partial class VariableResolver
{
    [GeneratedRegex(@"\{([^{}]+)\}")]
    private static partial Regex VariableRegex();

    /// <param name="template">The text with <c>{variables}</c>.</param>
    /// <param name="document">The project, or null.</param>
    /// <param name="sheet">The page, or null.</param>
    /// <param name="now">The date <c>{Date}</c> says; today when null.</param>
    /// <param name="lookup">CR-34: asked for every variable first; a non-null answer is the value (how a template block adds
    /// <c>{page}</c>, <c>{row.description}</c> and translated captions without this class knowing them).</param>
    public static string Resolve(string? template, ProjectDocument? document, Sheet? sheet, DateTimeOffset? now = null, Func<string, string?>? lookup = null)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        const string openSentinel = "\uE001";
        const string closeSentinel = "\uE002";
        var working = template.Replace("{{", openSentinel, StringComparison.Ordinal)
                              .Replace("}}", closeSentinel, StringComparison.Ordinal);

        var resolved = VariableRegex().Replace(working, match =>
        {
            var varName = match.Groups[1].Value.Trim();
            if (lookup?.Invoke(varName) is { } given)
            {
                return given;
            }

            if (TryResolve(varName, document, sheet, now, out var value))
            {
                return value;
            }

            return $"?{{{varName}}}";
        });

        return resolved.Replace(openSentinel, "{", StringComparison.Ordinal)
                       .Replace(closeSentinel, "}", StringComparison.Ordinal);
    }

    private static bool TryResolve(string name, ProjectDocument? document, Sheet? sheet, DateTimeOffset? now, out string value)
    {
        // Check Sheet.TitleBlock first (case-insensitive)
        if (sheet is not null)
        {
            foreach (var (k, v) in sheet.TitleBlock)
            {
                if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = v;
                    return true;
                }
            }
        }

        // Standard known variable mappings (TB-06)
        switch (name.ToLowerInvariant())
        {
            case "project.name":
                if (document is not null)
                {
                    value = document.Meta.Name;
                    return true;
                }
                break;
            case "project.description":
                if (document is not null)
                {
                    value = document.Meta.Description;
                    return true;
                }
                break;
            case "project.author":
            case "author":
                if (document is not null)
                {
                    value = document.Meta.Author;
                    return true;
                }
                break;
            case "sheet.number":
                if (sheet is not null)
                {
                    value = sheet.Number.ToString(CultureInfo.InvariantCulture);
                    return true;
                }
                break;
            case "sheet.title":
            case "sheet.description":
                if (sheet is not null)
                {
                    value = sheet.Title;
                    return true;
                }
                break;
            case "sheet.count":
            case "count":
                if (document is not null)
                {
                    value = document.Sheets.Count.ToString(CultureInfo.InvariantCulture);
                    return true;
                }
                break;
            case "date":
                value = (now ?? DateTimeOffset.Now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                return true;
            case "saved":
                if (document is not null)
                {
                    value = document.Meta.CreatedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    return true;
                }
                break;
            case "rev.index":
            case "rev.ix":
                if (document is not null && document.Revisions.Count > 0)
                {
                    value = document.Revisions[^1].Rev;
                    return true;
                }
                value = string.Empty;
                return true;
            case "rev.date":
            case "rev.dt":
                if (document is not null && document.Revisions.Count > 0)
                {
                    value = document.Revisions[^1].Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    return true;
                }
                value = string.Empty;
                return true;
            case "rev.description":
                if (document is not null && document.Revisions.Count > 0)
                {
                    value = document.Revisions[^1].Description;
                    return true;
                }
                value = string.Empty;
                return true;
            case "rev.author":
                if (document is not null && document.Revisions.Count > 0)
                {
                    value = document.Revisions[^1].Author;
                    return true;
                }
                value = string.Empty;
                return true;
            case "company":
                value = ResolveMetaProp(document, "company", "Company") ?? ResolveSheetTB(sheet, "Company", "company") ?? string.Empty;
                return true;
            case "customer":
            case "cust.":
                value = ResolveMetaProp(document, "customer", "Customer") ?? ResolveSheetTB(sheet, "Customer", "customer") ?? string.Empty;
                return true;
            case "vehicle":
                value = ResolveMetaProp(document, "vehicle", "Vehicle") ?? string.Empty;
                return true;
            case "proj.no":
            case "project.number":
                value = ResolveMetaProp(document, "number", "Project.Number", "proj.no") ?? string.Empty;
                return true;
            case "approvedby":
            case "approved.by":
                value = ResolveMetaProp(document, "approvedBy", "ApprovedBy") ?? ResolveSheetTB(sheet, "ApprovedBy") ?? string.Empty;
                return true;
            case "sheet.type":
                value = sheet is not null ? sheet.Kind.ToString() : string.Empty;
                return true;
            case "sheet.drawnby":
            case "drawnby":
                value = ResolveSheetTB(sheet, "CreatedBy", "DrawnBy", "drawnby") ?? string.Empty;
                return true;
            case "sheet.checkedby":
            case "checkedby":
                value = ResolveSheetTB(sheet, "CheckedBy", "checkedby") ?? string.Empty;
                return true;
            case "sheet.date":
                value = ResolveSheetTB(sheet, "DateOfIssue", "Date", "date") ?? string.Empty;
                return true;
        }

        // Custom fields: {Sheet.Custom.X} or {Project.Custom.X}
        if (sheet is not null && name.StartsWith("Sheet.Custom.", StringComparison.OrdinalIgnoreCase))
        {
            var customKey = name["Sheet.Custom.".Length..];
            if (sheet.TitleBlock.TryGetValue(customKey, out var tbVal))
            {
                value = tbVal;
                return true;
            }
            if (sheet.Ext.TryGetValue(customKey, out var extVal))
            {
                value = extVal;
                return true;
            }

            value = string.Empty;
            return true;
        }

        if (name.StartsWith("Project.Custom.", StringComparison.OrdinalIgnoreCase))
        {
            var customKey = name["Project.Custom.".Length..];
            if (document is not null)
            {
                if (document.Meta.Properties.TryGetValue("custom." + customKey, out var pVal) ||
                    document.Meta.Properties.TryGetValue(customKey, out pVal))
                {
                    value = pVal;
                    return true;
                }
            }

            value = string.Empty;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static string? ResolveMetaProp(ProjectDocument? document, params string[] keys)
    {
        if (document is null)
        {
            return null;
        }

        foreach (var key in keys)
        {
            if (document.Meta.Properties.TryGetValue(key, out var val))
            {
                return val;
            }
        }

        return null;
    }

    private static string? ResolveSheetTB(Sheet? sheet, params string[] keys)
    {
        if (sheet is null)
        {
            return null;
        }

        foreach (var key in keys)
        {
            if (sheet.TitleBlock.TryGetValue(key, out var val))
            {
                return val;
            }
        }

        return null;
    }
}
