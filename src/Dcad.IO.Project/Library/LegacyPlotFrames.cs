// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
using System.Text.Json.Nodes;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.IO.Project.Json;
using Dcad.IO.Project.Mapping;

namespace Dcad.IO.Project.Library;

/// <summary>
/// CR-35: the plot frame was called a sheet template. A project written before the rename keeps its frames under
/// <c>sheetTemplates</c>, the default under <c>settings.defaultSheetTemplateId</c> and a page's frame under <c>template</c>; they
/// are read into the new keys once, when the file is parsed. A frame of that time was flat (<c>paper</c>, <c>zoneColumns</c>,
/// <c>titleBlockWidthMm</c>, ...): it becomes a page format and the standard title block of its size (a block of CR-34's
/// cells and tables has no equivalent and is dropped). Nothing writes the old names (no migrator, CR-04).
/// </summary>
internal static class LegacyPlotFrames
{
    /// <summary>A library file of CR-34 (<c>{ formatVersion, template }</c>, the template flat) in the new form, in place.</summary>
    public static JsonNode UpgradeFile(JsonNode node)
    {
        if (node is JsonObject root)
        {
            Rename(root, "template", "plotFrame");
            if (root["plotFrame"] is JsonObject frame)
            {
                UpgradeFlat(frame);
            }
        }

        return node;
    }

    /// <summary>Renames the old keys of <paramref name="node"/> in place; true when it changed anything.</summary>
    public static bool Upgrade(string path, JsonNode node)
    {
        var changed = false;
        if (node is not JsonObject root)
        {
            return false;
        }

        if (path == ProjectLayout.ProjectFile)
        {
            changed |= Rename(root, "sheetTemplates", "plotFrames");
            if (root["plotFrames"] is JsonArray frames)
            {
                foreach (var frame in frames.OfType<JsonObject>())
                {
                    changed |= UpgradeFlat(frame);
                }
            }

            if (root["settings"] is JsonObject settings)
            {
                changed |= Rename(settings, "defaultSheetTemplateId", "defaultPlotFrameId");
            }
        }
        else if (ProjectLayout.Classify(path) == ProjectFileKind.Sheet)
        {
            changed |= Rename(root, "template", "plotFrame");
        }

        return changed;
    }

    /// <summary>A flat frame of before CR-35 becomes the new form, in place.</summary>
    private static bool UpgradeFlat(JsonObject frame)
    {
        if (frame.ContainsKey("format") || !frame.ContainsKey("paper"))
        {
            return false;
        }

        double Number(string key, double fallback) => frame[key] is JsonValue value && value.TryGetValue<double>(out var number) ? number : fallback;

        var format = new PageFormat
        {
            Paper = frame["paper"]?.GetValue<string>() ?? string.Empty,
            Orientation = frame["orientation"]?.GetValue<string>() is { } o && o.Equals("portrait", StringComparison.OrdinalIgnoreCase) ? PaperOrientation.Portrait : PaperOrientation.Landscape,
            WidthMm = Number("widthMm", 0),
            HeightMm = Number("heightMm", 0),
            MarginLeftMm = Number("marginLeftMm", 20),
            MarginTopMm = Number("marginTopMm", 5),
            MarginRightMm = Number("marginRightMm", 5),
            MarginBottomMm = Number("marginBottomMm", 5),
            Grid = new ReferenceGrid { Columns = (int)Number("zoneColumns", 0), Rows = (int)Number("zoneRows", 0), StripWidthMm = Number("zoneStripWidthMm", 5) },
        };
        var hasTitleBlock = frame["hasTitleBlock"] is not JsonValue flag || !flag.TryGetValue<bool>(out var has) || has;
        var names = frame["names"] is JsonObject map ? ValueDictionary.Create(map.Select(n => new KeyValuePair<string, string>(n.Key, n.Value?.GetValue<string>() ?? string.Empty))) : ValueDictionary<string, string>.Empty;
        var upgraded = new PlotFrame
        {
            Id = frame["id"]?.GetValue<string>() ?? string.Empty,
            Description = frame["description"]?.GetValue<string>() ?? string.Empty,
            Names = names,
            Format = format,
            TitleBlocks = hasTitleBlock ? [new TitleBlockPlacement { Block = StandardTitleBlock.Create(Number("titleBlockWidthMm", 180), Number("titleBlockHeightMm", 40)) }] : [],
        };

        var made = JsonSerializer.SerializeToNode(PlotFrameMapper.ToDto(upgraded), DcadJson.Options)!.AsObject();
        frame.Clear();
        foreach (var key in made.Select(n => n.Key).ToList())
        {
            var value = made[key];
            made.Remove(key);
            frame[key] = value;
        }

        return true;
    }

    private static bool Rename(JsonObject owner, string from, string to)
    {
        if (owner.ContainsKey(to) || !owner.ContainsKey(from))
        {
            return false;
        }

        var value = owner[from];
        owner.Remove(from);
        owner[to] = value;
        return true;
    }
}
