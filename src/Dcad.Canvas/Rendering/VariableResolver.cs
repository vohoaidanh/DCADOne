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

    public static string Resolve(string? template, ProjectDocument? document, Sheet? sheet, DateTimeOffset? now = null)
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
            case "customer":
            case "cust.":
            case "vehicle":
            case "proj.no":
            case "project.number":
            case "sheet.type":
            case "sheet.drawnby":
            case "drawnby":
            case "sheet.checkedby":
            case "checkedby":
            case "sheet.date":
                value = string.Empty;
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
            value = string.Empty;
            return true;
        }

        value = string.Empty;
        return false;
    }
}
